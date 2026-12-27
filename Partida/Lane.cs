using helengine;
using helengine.character.runtime;
using helengine.demake.play;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    // First observed run of randomint in timedTargets. The ordering is inferred
    // from size and side, independently of the player's attempted shots.
    static readonly int[] Observed = [0,2,0,2,1,0,2,1,0,2,1,0,1,2,0];
    readonly Random random = new(45);
    FngRules.TimedRound? round;
    Panel[] lane=null!;
    Panel wood=null!;
    int draws;
    bool reloading;
    double earliest;
    long roundStart;
    TimeSpan Elapsed=>TimeSpan.FromTicks((player.Events.Now-roundStart)*TimeSpan.TicksPerSecond/player.Frequency);

    void CreateLane(PlayWorld? world)
    {
        lane=[new(world,3553,-300,104),new(world,3518,-84,112),new(world,3585,220,108)];
        wood=new(world,3552,-431,6356,true);
    }

    void UpdateLane(bool reload)
    {
        if(reload && !reloading && clip<30 && reserve>0 && !Frozen)
        {
            reloading=true;
            player.After(1.65,()=>{
                var n=Math.Min(reserve,30-clip);
                clip+=n;reserve-=n;
                reloading=false;
                Console.WriteLine($"{player.Time:F3} reload {clip}/{reserve}");
            });
        }
        foreach(var p in lane)p.Step(player.Time);
        wood.Step(player.Time);
        if(player.Time<earliest)return;
        switch(stage)
        {
            case Stage.HipInstruction when !FngRules.Aiming(ADS):
                Change(Stage.Hip);
                break;
            case Stage.WoodInstruction:
                Change(Stage.Wood);
                break;
            case Stage.Wood when lane.Any(p=>!p.Raised):
                Change(Stage.TimedInstruction);
                break;
            case Stage.TimedInstruction when FngRules.CanRetryAfterReload(clip):
            case Stage.Retry when FngRules.CanRetryAfterReload(clip):
                Change(Stage.Timed);
                break;
        }
    }

    void EnterLaneStage()
    {
        // GSC has blocking dialogue and explicit waits. For the silent build the
        // combined lengths come from the transitions observed in the recording.
        switch(stage)
        {
            case Stage.HipInstruction:
                earliest=player.Time+5.9;
                break;
            case Stage.Hip:
                foreach(var p in lane)p.Move(true,player.Time);
                break;
            case Stage.WoodInstruction:
                earliest=player.Time+3.1;
                break;
            case Stage.Wood:
                foreach(var p in lane)p.Move(true,player.Time);
                wood.Move(true,player.Time);
                earliest=player.Time+3.75;
                break;
            case Stage.TimedInstruction:
                wood.Move(false,player.Time);
                foreach(var p in lane)p.Move(false,player.Time,.75);
                earliest=player.Time+9.42;
                break;
            case Stage.Timed:
                round=new();
                roundStart=player.Events.Now;
                NextTarget();
                player.After(FngRules.TimedRound.Duration.TotalSeconds,()=>{
                    round.OnTimeout();
                    Console.WriteLine($"{player.Time:F3} timed {round.Hits} passed={round.Passed}");
                    if(round.Passed==true)Change(Stage.Sidearm);
                    else Change(Stage.Retry);
                });
                break;
            case Stage.Retry:
                foreach(var p in lane)p.Move(false,player.Time,.75);
                earliest=player.Time+4;
                break;
        }
    }

    void NextTarget()
    {
        if(stage!=Stage.Timed || round==null || round.Active!=null)return;
        for(int attempt=0;attempt<100;attempt++)
        {
            int chosen=draws<Observed.Length?Observed[draws]:random.Next(3);
            draws++;
            if(!round.TrySelect(chosen,Elapsed))continue;
            lane[chosen].Move(true,player.Time);
            Console.WriteLine($"{player.Time:F3} timed raise {chosen}");
            return;
        }
        throw new InvalidOperationException("Selection outside the timed round");
    }

    void ShootLane(float3 eye,float3 direction,float reach)
    {
        if(stage is not (Stage.Hip or Stage.Wood or Stage.Timed))return;
        if(!FngRules.AcceptLaneHit(stall.Touches(player.Actor),stage==Stage.Hip,ADS))return;
        // Only the thin hinged sheet in this drill is penetrable. Static wall
        // contacts already limit reach. Do not give credit on the sheet alone.
        bool penetrated=wood.Test(eye,direction,reach,out float cover);
        if(penetrated)Console.WriteLine($"{player.Time:F3} plywood {cover/Scale:F2}u");
        int target=-1;
        for(int i=0;i<lane.Length;i++)
        {
            if(!lane[i].Test(eye,direction,reach,out var d))continue;
            target=i;
            reach=d;
        }
        if(target<0)return;
        if(stage==Stage.Timed && !round!.OnLaneHit(target,Elapsed,true))return;
        Console.WriteLine($"{player.Time:F3} lane {target} {reach/Scale:F1}u throughWood={penetrated && reach>cover}");
        hits++;
        lane[target].Move(false,player.Time);
        if(stage==Stage.Hip && lane.All(p=>!p.Raised))Change(Stage.WoodInstruction);
        else if(stage==Stage.Timed)player.After(FngRules.TimedRound.Interval.TotalSeconds,NextTarget);
    }

    sealed class Panel
    {
        readonly Entity? mesh;
        readonly TriggerBox face;
        double start,travel=.25;
        bool up;
        float fraction,from;
        public bool Raised=>up;

        public Panel(PlayWorld? world,int x,int y,int first,bool sheet=false)
        {
            var pivot=Map(x,y,4);
            float left=x==3585?-11:-11.5f;
            face=sheet ? new(pivot+Map(-48,-2,18),pivot+Map(48,-2.5f,82))
                : new(pivot+Map(left,-3.9f,23),pivot+Map(left+22,-4.1f,65));
            mesh=world?.BrushFace(sheet?"wc/ch_plywood01":"wc/killhouse_target1",first,sheet?32:4,2);
            if(mesh!=null)mesh.LocalPosition=pivot;
        }

        public void Move(bool open,double now,double seconds=.25)
        {
            if(up==open)return;
            start=now;
            travel=seconds;
            from=fraction;
            up=open;
        }

        public void Step(double time)
        {
            double t=Math.Clamp((time-start)/travel,0,1);
            double ramp=(up?.1:travel==.75?.25:0)/travel;
            if(t<ramp)t=t*t/(2*ramp*(1-ramp));
            else if(t>1-ramp)t=1-(1-t)*(1-t)/(2*ramp*(1-ramp));
            else t=(t-ramp*.5)/(1-ramp);
            fraction=float.Lerp(from,up?1:0,(float)t);
            if(mesh!=null)
            {
                float4.CreateFromYawPitchRoll(0,(fraction-1)*MathF.PI*.5f,0,out var rotation);
                mesh.LocalOrientation=rotation;
            }
        }

        public bool Test(float3 eye,float3 direction,float reach,out float distance)
        {
            distance=0;
            return up && fraction>=1 && face.Raycast(eye,direction,reach,out distance);
        }
    }
}
