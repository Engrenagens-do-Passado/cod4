using helengine;
using helengine.character.runtime;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    // *28 and *29 info_volume from killhouse.ff.
    readonly TriggerBox firstRoom=new(Map(-182,-279,4),Map(112,-590,86));
    readonly TriggerBox finalRoom=new(Map(225,41,4),Map(536,-149,104));
    readonly ProjectileProfile flashProfile=new()
    {
        Gravity=800*Scale, Restitution=.25f, TangentialRetention=.6f,
        InterpolateByIncidence=true, StopSpeed=20*Scale, Response=ProjectileResponse.Bounce
    };
    ProjectileMotion? grenade;
    float3 tracked;
    long launchTick, release=long.MaxValue;
    bool Throwing=>release!=long.MaxValue;

    void UpdateFlash(float3 eye,float3 dir,bool press)
    {
        long now=player.Events.Now;
        if(press && !Frozen && !Throwing && grenade==null && flashCount>0 && !reloading && player.Time>=ready)
        {
            // common.ff flash_grenade, holdFireTime + fireDelay.
            release=now+(long)Math.Round(player.Frequency*.75);
            ready=player.Time+1;
            Console.WriteLine($"{player.Time:F3} prepare flash");
        }
        if(now>=release)
        {
            release=long.MaxValue;
            float3 velocity=dir*(940*Scale)+float3.UnitY*(120*Scale);
            float3 unit=velocity/velocity.Length();
            velocity+=unit*float3.Dot(unit,player.Actor.Velocity);
            grenade=new ProjectileMotion(scene,flashProfile,eye,velocity);
            launchTick=now;
            tracked=eye;
            flashCount--;
            Console.WriteLine($"{player.Time:F3} launch flash left={flashCount}");
        }
        if(grenade==null)return;
        var model=flashItems[flashCount];
        if(now>launchTick)grenade.Step(player.Frequency,out _);
        if(model!=null)
        {
            model.LayerMask=1;
            model.LocalPosition=grenade.Position;
        }
        long age=now-launchTick;
        if(age<player.Frequency)
        {
            // track_grenade_origin samples at 20 Hz until death.
            if(age%(player.Frequency/20)==0)tracked=grenade.Position;
            return;
        }
        grenade=null;
        if(model!=null)model.LayerMask=0;
        static bool Inside(TriggerBox volume,float3 point)=>volume.Overlaps(new TriggerBox(point,point));
        Console.WriteLine($"{player.Time:F3} flash tracker {tracked.X/Scale:F2},{-tracked.Z/Scale:F2},{tracked.Y/Scale:F2}");
        if(stage==Stage.FlashDoor && Inside(firstRoom,tracked))Change(Stage.FourthDoor);
        else if(stage==Stage.FlashFinal && Inside(finalRoom,tracked))Pop(Stage.Sixth);
    }
}
