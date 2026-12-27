using System.Numerics;
using helengine;
using helengine.character.runtime;
using helengine.demake.play;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    // Local clip-model bounds at 0x54fa701 + (index-1)*72, minus one unit of padding.
    readonly TriggerBox approach=new(Map(-266,-1192.5f,-2.5f),Map(236.5f,-1499.5f,22.5f));
    readonly TriggerBox reveal=new(Map(-264.5f,-1030.5f,-8),Map(-6,-1363.5f,32));
    readonly TriggerBox ladderBase=new(Map(326,-920,4),Map(414,-1008,63.5f));
    readonly TriggerBox ladderBody=new(Map(350,-920,156),Map(398,-992,164));
    readonly TriggerBox ladderTop=new(Map(266,-876,484),Map(290,-1040,556));
    readonly TriggerBox deck=new(Map(84,-619,484),Map(332,-1039,556));
    readonly TriangleInstance hangar;
    TriangleInstance barrier=null!;
    Entity[] leaves=[];
    double firstSlide=double.PositiveInfinity, mainSlide=double.PositiveInfinity;
    int sprintUsed;
    bool sprinting;

    public static bool LocalHangar(Vector3 p)=>Math.Abs(p.X)<190*Scale && Math.Abs(p.Z)<1.1f*Scale
        && Math.Abs(p.Y)<165*Scale;

    void InitializeHangar(PlayWorld? world)
    {
        var climb=new VolumeLocomotion(player.Actor,new VolumeSettings { ClimbSpeed=80*Scale });
        climb.AddLadder(new TriggerBox(Map(349,-940.5f,4),Map(357.2f,-971.5f,486)),float3.UnitX);
        player.Locomotion=climb;
        var clip=new SceneGeometry();
        clip.AddGroup(92);
        clip.SetBoxCollider(92,new(Map(-222,-1182,4),Map(145,-1187,334)));
        barrier=scene.AddInstance(clip[92].Geometry);
        if(world!=null)
            leaves=[
                world.BrushFace("wc/me_warehouse_corrogated",1736,8,4),
                world.BrushFace("wc/ch_factory_rustybeam3",3227,124,2),
                world.BrushFace("wc/me_metal_grey_01",4064,132,2)
            ];
        Slide();
    }

    void Slide()
    {
        double t=Math.Clamp(player.Time-mainSlide,0,8);
        double fraction=t<.3?t*t/.6/7.85:(t-.15)/7.85;
        float dx=(float)(40*Math.Clamp((player.Time-firstSlide)*10,0,1)+110*fraction);
        float3 position=Map(-32+dx,-1193,169);
        if(hangar.Pose.Position==position)return;
        hangar.Pose=new PlatformPose(position,0);
        foreach(var leaf in leaves)leaf.LocalPosition=position;
    }

    public void PrepareMovement(float forward,string buttons)
    {
        bool run=!Frozen && buttons.Contains('T') && forward*127>=105 &&
            4*player.Frequency-sprintUsed>=(sprinting?1:player.Frequency);
        if(run)sprintUsed++;
        else if(!buttons.Contains('T'))sprintUsed=Math.Max(0,sprintUsed-1);
        if(run!=sprinting)Console.WriteLine($"{player.Time:F3} sprint={run}");
        sprinting=run;
        player.SpeedScale=run?1.5f:1;
        if(stage>=Stage.Yard)Slide();
        if(stage==Stage.Rappelling)DriveRope();
    }

    void UpdateHangar()
    {
        if(stage==Stage.Yard && approach.Touches(player.Actor))
        {
            mainSlide=player.Time;
            Change(Stage.Hangar);
        }
        if(stage==Stage.Hangar && reveal.Touches(player.Actor))
        {
            Change(Stage.Briefing);
            player.After(3,()=>{
                barrier.Enabled=false;
                Console.WriteLine($"{player.Time:F3} ship_hanger_clip removed");
            });
        }
        if(stage==Stage.Briefing && ladderBase.Touches(player.Actor))
            Change(Stage.Ladder);
        if(stage==Stage.Ladder && ladderBody.Touches(player.Actor))
            Change(Stage.Climbing);
        if(stage==Stage.Climbing && ladderTop.Touches(player.Actor) && deck.Touches(player.Actor))
            Change(Stage.Course);
    }
}
