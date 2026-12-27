using System.Numerics;
using helengine;
using helengine.character.runtime;
using helengine.demake.play;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    // killhouse.ff *7 and *94. The second trigger extends down the stairwell.
    readonly TriggerBox upperDeck=new(Map(32.798f,-118.573f,164),Map(564,-705.5f,183));
    readonly TriggerBox stairs=new(Map(-180,-64,6),Map(262,-144,228));
    readonly TriggerBox fourth=new(Map(-182,-164,4),Map(106,-588,68));
    readonly TriggerBox fifth=new(Map(212,-283,4),Map(482,-503,68));
    readonly TriggerBox sprintGate=new(Map(542,-172,4),Map(570,-260,68));
    readonly TriggerBox finish=new(Map(231,-590,4),Map(831,-881.6975f,63.5f));
    int courseAmmo;
    bool sprinted;
    BridgeTarget[] bridge=null!;

    void CreateBridge(PlayWorld? world)
    {
        bridge=[
            new(world,9,36,381,-137,164,270,23,0,true),
            new(world,11,40,124,-294,164,294,23,4,false),
            new(world,37,72,231,-373,164,270,15,4,false),
            new(world,13,44,-137,-105,4,0,23,0,true),
            new(world,15,48,83,-555,4,90,23,0,true),
            new(world,17,52,-74,-445,4,75,23,-.5f,true),
            new(world,19,56,462,-347,4,180,23,-4,true),
            new(world,30,68,338,-421,4,100,23,-1,true),
            new(world,21,60,483,-16,4,270,23,0,true),
            new(world,23,64,396,-38,4,294,11,4,false)
        ];
    }

    void UpdateBridge()
    {
        if(stage<Stage.Bridge)return;
        if(stage==Stage.Bridge && upperDeck.Touches(player.Actor))Pop(Stage.Window);
        else if(stage==Stage.Stairs && stairs.Touches(player.Actor))Pop(Stage.Basement);
        else if(stage==Stage.FourthDoor && fourth.Touches(player.Actor))Pop(Stage.Fourth);
        else if(stage==Stage.FifthDoor && fifth.Touches(player.Actor))Pop(Stage.Fifth);
        else if(stage==Stage.Sprint && sprintGate.Touches(player.Actor))Change(Stage.Finish);
        if(stage is Stage.Sprint or Stage.Finish && sprinting)sprinted=true;
        if(stage==Stage.Finish && sprinted && finish.Touches(player.Actor))
        {
            int used=courseAmmo-(clip+reserve+pistolClip);
            double bonus=.2*Math.Max(0,15-Math.Max(0,used-20));
            double elapsed=player.Time-ropeStart;
            double total=elapsed-bonus;
            int difficulty=total>40?0:total>26?1:total>20?2:3;
            Console.WriteLine($"{player.Time:F3} cleared {elapsed:F3}s fired={used} bonus={bonus:F1} total={total:F3}s recommended={difficulty}");
            Change(Stage.Debrief);
        }
        foreach(var target in bridge)target.Step(player.Time);
    }

    void Pop(Stage next)
    {
        Change(next);
        foreach(var t in bridge)
            if(t.Group==next)t.Raise(player.Time+random.NextDouble()*.2);
    }

    void ShootBridge(float3 eye,float3 direction,float reach)
    {
        if(stage is not (Stage.Window or Stage.Basement or Stage.Fourth or Stage.Fifth or Stage.Sixth))return;
        BridgeTarget? first=null;
        foreach(var t in bridge)
        {
            if(!t.Test(eye,direction,reach,out float d))continue;
            first=t;
            reach=d;
        }
        if(first==null)return;
        Console.WriteLine($"{player.Time:F3} bridge target *{first.Id} at {reach/Scale:F1}u");
        hits++;
        first.Lower(player.Time);
        if(bridge.Where(t=>t.Group==stage).All(t=>t.Hit))
            Change(stage switch {
                Stage.Window=>Stage.Stairs, Stage.Basement=>Stage.FlashDoor, Stage.Fourth=>Stage.FifthDoor,
                Stage.Fifth=>Stage.FlashFinal, Stage.Sixth=>Stage.Sprint, _=>throw new InvalidOperationException()
            });
    }

    // killhouse_code.gsc cargoship_targets. Only the painted panel scores.
    sealed class BridgeTarget
    {
        readonly Entity? mesh;
        readonly float3 pivot;
        readonly Vector3 axle;
        readonly TriggerBox face;
        readonly float sin,cos,closed;
        public readonly int Id;
        public Stage Group=>Id switch {
            9 or 11 or 37=>Stage.Window, 13=>Stage.Basement, 15 or 17=>Stage.Fourth,
            19 or 30=>Stage.Fifth, 21 or 23=>Stage.Sixth, _=>throw new InvalidOperationException()
        };
        double start=double.PositiveInfinity;
        bool ready;
        public bool Hit { get; private set; }

        public BridgeTarget(PlayWorld? world,int id,int first,int x,int y,int z,int yaw,int bottom,float depth,bool reverse)
        {
            Id=id;
            pivot=Map(x,y,z);
            sin=MathF.Sin(yaw*Rad);
            cos=MathF.Cos(yaw*Rad);
            axle=new(sin,0,cos);
            closed=(reverse?-1:1)*MathF.PI*.5f;
            face=new TriggerBox(Map(depth-.1f,18,bottom),Map(depth+.1f,-18,bottom+62));
            mesh=world?.BrushFace("wc/killhouse_target1",first,4,2);
            if(mesh!=null)mesh.LocalPosition=pivot;
            Step(0);
        }

        public void Raise(double when)=>start=when;
        public void Lower(double when)
        {
            start=when;
            Hit=true;
            ready=false;
        }

        public void Step(double now)
        {
            float t=(float)Math.Clamp((now-start)*4,0,1);
            ready=!Hit && t==1;
            if(mesh==null)return;
            var q=Quaternion.CreateFromAxisAngle(axle,closed*(Hit?t:1-t));
            mesh.LocalOrientation=new(q.X,q.Y,q.Z,q.W);
        }

        public bool Test(float3 eye,float3 dir,float reach,out float d)
        {
            float3 Local(float3 v)=>new(cos*v.X-sin*v.Z,v.Y,sin*v.X+cos*v.Z);
            d=0;
            return ready && face.Raycast(Local(eye-pivot),Local(dir),reach,out d);
        }
    }
}
