using helengine;
using helengine.character.runtime;
using static Cod4.Campaign.Program;

namespace Cod4.Campaign;

internal sealed partial class Drill
{
    readonly TriggerBox mp5Item=new(Map(114,-965,513),Map(124,-985,519));
    readonly (float3 Point,float Yaw,float Pitch,float Roll)[] flashes=[
        (Map(119.4f,-1014.4f,518),107.8f,0,90),
        (Map(119.4f,-1010.4f,516.2f),87.0002f,29.5002f,0),
        (Map(113.8f,-1007,516.3f),152.3f,325.5f,179.997f),
        (Map(120.6f,-1007.1f,518),168.8f,0,90)
    ];
    readonly bool[] collected=new bool[4];
    int flashCount;
    bool hasMp5;

    void UpdateCourse(float3 eye,float3 dir,bool use)
    {
        if(stage!=Stage.Course)return;
        if(use && !hasMp5 && !usingSidearm)
        {
            if(mp5Item.TryAim(eye,dir,64*Scale,out float align) && align>.9f)
            {
                hasMp5=true;
                clip=30;
                reserve=390;
                ready=player.Time+.6;
                Console.WriteLine($"{player.Time:F3} mp5 alignment={align:F3}");
                if(g36!=null && mp5!=null)
                {
                    g36.LocalPosition=mp5.LocalPosition;
                    g36.LocalOrientation=mp5.LocalOrientation;
                }
            }
            else Console.WriteLine($"{player.Time:F3} MP5 out of reach {align:F3}");
        }
        // The GSC gives one charge per item. Pickup radius is estimated from
        // the moment the four models leave the case in the recorded approach.
        for(int i=0;i<flashes.Length;i++)
        {
            if(collected[i])continue;
            var delta=flashes[i].Point-player.Actor.Center;
            if(delta.Length()>45*Scale)continue;
            collected[i]=true;
            flashCount++;
            if(flashItems[i] is {} model)model.LayerMask=0;
            Console.WriteLine($"{player.Time:F3} flash {i} total={flashCount}");
        }
        if(hasMp5 && !usingSidearm && flashCount==4)
        {
            Change(Stage.Kit);
            player.After(13.9,()=>Change(Stage.Rope));
        }
    }
}
