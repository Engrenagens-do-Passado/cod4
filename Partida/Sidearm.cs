using System.Numerics;
using helengine;
using helengine.character.runtime;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    readonly TriggerBox pistol=new(Map(3221,-767,36),Map(3238,-781,42));
    readonly TriggerBox melon=new(Map(3493.617f,-1053.814f,44),Map(3522.383f,-1081.186f,60));
    readonly TriangleInstance door;
    readonly Entity? doorModel;
    double opening=double.PositiveInfinity;
    double ready;
    bool hasSidearm,usingSidearm;
    int pistolClip;

    public static bool LocalDoor(Vector3 point)=>point.X>=-48.1f*Scale && point.X<=.1f*Scale
        && point.Y>=-44.6f*Scale && point.Y<=42.1f*Scale && point.Z>=-2.1f*Scale && point.Z<=.1f*Scale;

    void UpdateDoor()
    {
        // open_firing_range_door, 88 degrees in 1 s, 0.5 s acceleration.
        double t=Math.Clamp(player.Time-opening,0,1);
        float angle=(float)((t<=.5?t*t:t-.25)/.75)*88*Rad;
        door.Pose=new PlatformPose(Map(3096,-1182,50),angle);
        if(doorModel!=null)
        {
            doorModel.LocalPosition=door.Pose.Position;
            doorModel.LocalOrientation=door.Orientation;
        }
    }

    void UpdateSidearm(float3 eye,float3 dir,bool use,bool swap,bool knife)
    {
        if(stage==Stage.Sidearm && use && !hasSidearm)
        {
            if(pistol.TryAim(eye,dir,64*Scale,out float alignment) && alignment>.90f)
            {
                Console.WriteLine($"{player.Time:F3} {FngRules.Sidearm} alignment={alignment:F3} show_melon");
                hasSidearm=true;
                usingSidearm=true;
                pistolClip=12;
                ready=player.Time+.45;
                Change(Stage.SwitchRifle);
            }
            else Console.WriteLine($"{player.Time:F3} USP out of reach {alignment}");
        }
        if(swap && hasSidearm && player.Time>=ready)
        {
            usingSidearm=!usingSidearm;
            ready=player.Time+.45;
            if(stage==Stage.SwitchRifle && !usingSidearm)Change(Stage.SwitchBack);
            else if(stage==Stage.SwitchBack && usingSidearm)Change(Stage.Knife);
            Console.WriteLine($"{player.Time:F3} selected {(usingSidearm?FngRules.Sidearm:FngRules.Primary)}");
        }
        if(stage==Stage.Knife && knife)
        {
            float reach=64*Scale;
            if(scene.Raycast(eye,dir,reach,out var obstruction))reach=obstruction.Distance;
            if(melon.Raycast(eye,dir,reach,out var hit))
            {
                Console.WriteLine($"{player.Time:F3} scr_watermelon {hit/Scale:F2}u");
                Change(Stage.Exit);
                opening=player.Time;
                // Silent interval up to report_to_price, estimated from the exit objective.
                player.After(5.1,()=>{
                    Change(Stage.Yard);
                    firstSlide=player.Time;
                });
            }
            else Console.WriteLine($"{player.Time:F3} melee miss reach={reach/Scale:F2}u");
        }
        if(player.Time>=opening && player.Time<=opening+1.01)UpdateDoor();
    }
}
