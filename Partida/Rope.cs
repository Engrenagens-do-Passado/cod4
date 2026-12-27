using helengine;
using helengine.character.runtime;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    readonly TriggerBox ropeUse=new(Map(114,-608,520),Map(166,-692,536));
    double ropeStart;
    float3 ropeFrom;

    void UpdateRope(bool use)
    {
        if(stage!=Stage.Rope || !use)return;
        if(!ropeUse.Touches(player.Actor))
        {
            Console.WriteLine($"{player.Time:F3} rope out of reach");
            return;
        }
        Change(Stage.Rappelling);
        ropeStart=player.Time;
        courseAmmo=clip+reserve+pistolClip;
        ropeFrom=player.Actor.Center;
        player.After(.2+1.5,()=>{
            var miss=(player.Actor.Center-RopePoint(1.7)).Length()/Scale;
            Console.WriteLine($"{player.Time:F3} rope link error={miss:F3}u");
            if(miss>1)throw new InvalidOperationException("Deck obstructed the rope");
            Change(Stage.Bridge);
        });
        player.After(60,()=>{ if(stage>=Stage.Bridge && stage<Stage.Debrief)Change(Stage.Expired); });
    }

    // killhouse_code.gsc rope(): the tag tracks the player's feet.
    float3 RopePoint(double elapsed)
    {
        var standing=float3.UnitY*(player.Actor.Height*.5f);
        var top=Map(152,-642,490)+standing;
        var bottom=Map(154,-616,180)+standing;
        if(elapsed<.2)return ropeFrom+(top-ropeFrom)*(float)(elapsed/.2);
        double t=Math.Min(1.5,elapsed-.2);
        double distance=t<1?t*t*.5:t<1.3?t-.5:.9-(1.5-t)*(1.5-t)/.4;
        return top+(bottom-top)*(float)(distance/.9);
    }

    void DriveRope()
    {
        double t=player.Time-ropeStart;
        player.QueueDrive((RopePoint(t+1d/player.Frequency)-RopePoint(t))*player.Frequency);
    }
}
