using helengine;
using helengine.character.runtime;
using helengine.demake.play;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    enum Stage { Rifle, Station, Aim, Upper, Lower, Prompt, Inversion, HipInstruction, Hip, WoodInstruction, Wood,
        TimedInstruction, Timed, Retry, Sidearm, SwitchRifle, SwitchBack, Knife, Exit, Yard, Hangar, Briefing,
        Ladder, Climbing, Course, Kit, Rope, Rappelling, Bridge, Window, Stairs, Basement, FlashDoor,
        FourthDoor, Fourth, FifthDoor, Fifth, FlashFinal, Sixth, Sprint, Finish, Debrief, Expired }
    readonly CharacterSimulation player;
    readonly StaticTriangleScene scene;
    readonly TriggerBox stall = new(Map(3500,-808,4),Map(3604,-892,96));
    readonly TriggerBox rifle = new(Map(3150,-770,36),Map(3186,-783,43));
    readonly Target[] boards;
    Stage stage;
    int clip, reserve, hits;
    string previous="";
    double nextShot;
    public bool Frozen => stage is Stage.Inversion or Stage.Rappelling or Stage.Expired;
    public float ADS { get; private set; }
    public string Status => $"{stage},{clip},{reserve},{hits}";

    public Drill(CharacterSimulation sim,StaticTriangleScene geometry,PlayWorld? world,TriangleInstance hinge,TriangleInstance slide)
    {
        player=sim;
        scene=geometry;
        door=hinge;
        doorModel=world?.BrushFace("wc/ch_door_14",28,24,12);
        UpdateDoor();
        hangar=slide;
        InitializeHangar(world);
        boards=[new(world,true),new(world,false)];
        CreateLane(world);
        CreateBridge(world);
        FindEquipment(world);
    }

    void Change(Stage next)
    {
        Console.WriteLine($"{player.Time:F3} {stage} -> {next}");
        stage=next;
        if(stage==Stage.Upper) boards[0].Raise(true);
        if(stage==Stage.Lower) boards[1].Raise(true);
        if(stage==Stage.Prompt) player.After(.1,()=>Change(Stage.Inversion));
        EnterLaneStage();
    }

    public void Update(float3 eye,float3 dir,string buttons)
    {
        bool Press(char key)=>buttons.Contains(key) && !previous.Contains(key);
        ADS=Math.Clamp(ADS+(buttons.Contains('A') && !Frozen && clip+reserve>0 ? 1:-1)/(.2f*player.Frequency),0,1);
        foreach(var board in boards)board.Step(player.Frequency);
        if(stage==Stage.Rifle && Press('U'))
        {
            if(rifle.TryAim(eye,dir,64*Scale,out float align) && align>.90f)
            {
                clip=30;reserve=420;
                Console.WriteLine($"{player.Time:F3} {FngRules.Primary} alignment={align:F3}");
            }
            else Console.WriteLine($"Use out of reach {align}");
        }
        if(player.Events.Now%(player.Frequency/20)==0)
        {
            if(stage==Stage.Rifle && FngRules.HasReserve(reserve))Change(Stage.Station);
            if(stage==Stage.Station && stall.Touches(player.Actor))Change(Stage.Aim);
            if(stage==Stage.Aim && FngRules.Aiming(ADS))Change(Stage.Upper);
        }
        if(Press('N') && stage==Stage.Inversion)Change(Stage.HipInstruction);
        UpdateLane(Press('R'));
        UpdateSidearm(eye,dir,Press('U'),Press('S'),Press('K'));
        UpdateHangar();
        UpdateCourse(eye,dir,Press('U'));
        UpdateRope(Press('U'));
        UpdateFlash(eye,dir,Press('G'));
        UpdateBridge();
        if(Press('F') && !Frozen && (usingSidearm?pistolClip:clip)>0 && !reloading && player.Time>=Math.Max(nextShot,ready))
        {
            if(usingSidearm)pistolClip--;else clip--;
            nextShot=player.Time+(usingSidearm?.15:.08);
            var distance=scene.Raycast(eye,dir,100,out var hit)?hit.Distance:100;
            Console.WriteLine($"{player.Time:F3} shot obstruction={distance/Scale:F1}u");
            ShootLane(eye,dir,distance);
            ShootBridge(eye,dir,distance);
            if(stage is Stage.Upper or Stage.Lower && FngRules.Aiming(ADS))
            {
                var board=boards[stage==Stage.Upper?0:1];
                if(board.Test(eye,dir,distance))
                {
                    hits++;
                    board.Raise(false);
                    Change(stage==Stage.Upper?Stage.Lower:Stage.Prompt);
                }
            }
        }
        DrawEquipment(eye);
        previous=buttons;
    }

    sealed class Target
    {
        readonly Entity? mesh;
        readonly float3 pivot;
        readonly float sign;
        readonly TriggerBox face;
        bool raised;
        float progress;
        public Target(PlayWorld? world,bool upper)
        {
            sign=upper ? -1 : 1;
            pivot=upper ? Map(3553,-434,208):Map(3553,-506,8);
            float z=upper ? -78:30;
            face=new TriggerBox(Map(-12,-3.9f,z-12),Map(12,-4.1f,z+12));
            if(world!=null)
            {
                mesh=world.BrushFace("wc/rangetarget",upper?4:0,4,2);
                mesh.LocalPosition=pivot;
            }
        }
        public void Raise(bool open)=>raised=open;
        float Roll=>sign*(1-progress)*MathF.PI*.5f;
        public void Step(int hz)
        {
            progress=Math.Clamp(progress+(raised?4f:-4f)/hz,0,1);
            if(mesh!=null)
            {
                float4.CreateFromYawPitchRoll(0,Roll,0,out var q);
                mesh.LocalOrientation=q;
            }
        }
        public bool Test(float3 eye,float3 dir,float reach)
        {
            float3 Local(float3 v)=>new(v.X,v.Y*MathF.Cos(Roll)+v.Z*MathF.Sin(Roll),
                v.Z*MathF.Cos(Roll)-v.Y*MathF.Sin(Roll));
            return face.Raycast(Local(eye-pivot),Local(dir),reach,out _);
        }
    }
}
