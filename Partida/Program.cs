using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using helengine;
using helengine.character.runtime;
using helengine.demake.play;

namespace Cod4.Campaign;

internal static class Program
{
    internal const float Rad = MathF.PI / 180;
    internal const float Scale = .0254f;
    internal static float3 Map(float x,float y,float z) => new(x*Scale,z*Scale,-y*Scale);
    internal static Vector3 V(float3 p) => new((float)p.X,(float)p.Y,(float)p.Z);

    sealed record Profile(MotionTargets Motion, CapsuleSettings Physics,double JumpInterval,string NonSolid);
    sealed record Input(double Time, float Yaw, float Pitch,float Forward,float Right,string Buttons)
    {
        public static Input Parse(string line)
        {
            var s=line.Split(',');
            return new(double.Parse(s[0]),float.Parse(s[1]),float.Parse(s[2]),
                float.Parse(s[3]),float.Parse(s[4]),s[5]);
        }
    }

    static int Main(string[] args)
    {
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            if(args is ["--prepare" or "--prepare-yard" or "--prepare-course" or "--prepare-bridge",var zone,var output,var project])
            {
                Prepare.ConvertObjects(zone,output,project,args[0]);
                return 0;
            }
            if (args.Length is <4 or >5) throw new ArgumentException("cod4-root scratch inputs.csv trace.csv [new.mp4]");
            Run(Path.GetFullPath(args[0]),Path.GetFullPath(args[1]),args[2],args[3],
                args.Length==5 ? Path.GetFullPath(args[4]) : null);
            return 0;
        }
        catch(Exception e) { Console.Error.WriteLine(e);return 1; }
    }

    static void Run(string project,string scratch,string input,string trace,string? video)
    {
        var samples=File.ReadLines(input).Skip(1).Select(Input.Parse).ToArray();
        if(samples[0].Time!=0 || samples.Zip(samples.Skip(1)).Any(p=>p.First.Time>=p.Second.Time))
            throw new InvalidDataException("Unexpected input timing");
        var profile=JsonSerializer.Deserialize<Profile>(File.ReadAllText(Path.Combine(project,"scene.json")),
            new JsonSerializerOptions {Converters={new JsonStringEnumConverter()}})!;
        var root=Path.Combine(project,"private","fng");
        var nonSolid=new Regex(profile.NonSolid+"|/com_stain|/utility_light|/rangetarget|/killhouse_target");
        var collision=new WorldCollision(t=>!nonSolid.IsMatch(t.Material));
        var door=new WorldCollision();
        var hangar=new WorldCollision();
        void Collect(PlayTriangle t)
        {
            if(t.Material=="wc/ch_door_14" && Drill.LocalDoor(t.A) && Drill.LocalDoor(t.B) && Drill.LocalDoor(t.C))
                door.Add(t);
            else if(t.Material=="wc/me_warehouse_corrogated" && Drill.LocalHangar(t.A) &&
                Drill.LocalHangar(t.B) && Drill.LocalHangar(t.C))hangar.Add(t);
            else collision.Add(t);
        }
        int hz=profile.Physics.Frequency;
        const int fps=30;
        int ticks=(int)Math.Round(samples[^1].Time*hz);
        if(hz%fps!=0 || ticks%(hz/fps)!=0) throw new InvalidDataException("Incomplete video frame");
        Directory.CreateDirectory(scratch);
        using var world=video==null ? null : PlayWorld.Load(root,scratch,Scale,Collect,1d/hz);
        if(world==null) PlayWorld.ReadGeometry(root,Scale,Collect);
        foreach(string kit in new[]{"objects","yard","course","bridge"})
            Drill.LoadEquipment(project,world,collision,kit);
        var geometry=collision.Complete();
        var hinge=geometry.AddInstance(door.Complete());
        var slide=geometry.AddInstance(hangar.Complete());
        using var standalone=world==null ? PlayWorld.Create(scratch,1d/hz) : null;
        var core=world?.Core ?? standalone!.Core;
        var center=Map(3072,-1155,4)+float3.UnitY*(profile.Physics.Height*.5f);
        // iw3mp.exe sub_40f7f0 -> sub_4156c0, standing step height at 0x70a6e0.
        var settings=profile.Physics with { StepHeight=18*Scale };
        using var actor=new CapsuleMotor(core,geometry,settings,center);
        using var sim=new CharacterSimulation(actor,profile.Motion,profile.JumpInterval);
        var drill=new Drill(sim,geometry,world,hinge,slide);
        using var log=new StreamWriter(new FileStream(trace,FileMode.CreateNew,FileAccess.Write));
        log.WriteLine("tick,time,x,y,eyeZ,yaw,pitch,forward,right,buttons,ads,stage,clip,reserve,hits");
        world?.StartVideo(video!,640,360,fps);
        for(int i=0,index=0;i<ticks;i++)
        {
            double t=i/(double)hz;
            while(index+1<samples.Length && samples[index+1].Time<=t)index++;
            var a=samples[index];var b=samples[index+1];
            float f=(float)((t-a.Time)/(b.Time-a.Time));
            float yaw=float.Lerp(a.Yaw,b.Yaw,f),pitch=float.Lerp(a.Pitch,b.Pitch,f);
            sim.Yaw=yaw*Rad;
            sim.Pitch=pitch*Rad;
            drill.PrepareMovement(a.Forward,a.Buttons);
            sim.Step(drill.Frozen ? 0 : a.Forward,drill.Frozen ? 0 : a.Right);
            var eye=actor.Center+float3.UnitY*(60*Scale-actor.Height*.5f);
            var dir=new float3(MathF.Cos(sim.Yaw)*MathF.Cos(sim.Pitch),MathF.Sin(sim.Pitch),-MathF.Sin(sim.Yaw)*MathF.Cos(sim.Pitch));
            drill.Update(eye,dir,a.Buttons);
            log.WriteLine($"{i},{t:F5},{eye.X/Scale:F3},{-eye.Z/Scale:F3},{eye.Y/Scale:F3},{yaw:F3},{pitch:F3},{a.Forward},{a.Right},{a.Buttons},{drill.ADS:F3},{drill.Status}");
            if(world!=null && (i+1)%(hz/fps)==0)
                world.Capture(V(eye),V(dir),2*MathF.Atan(180/float.Lerp(373.5f,605f,drill.ADS)));
        }
        world?.Complete();
        Console.WriteLine($"ticks={ticks} seconds={sim.Time:F3} frames={world?.Frames} contacts={collision.Accepted} status={drill.Status}");
    }
}
