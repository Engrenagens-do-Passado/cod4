using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using helengine;
using helengine.files;
using helengine.demake.play;
using static Cod4.Campaign.Program;

namespace helengine.demake.play
{
    public sealed partial class PlayWorld
    {
        internal Dictionary<string,Entity> Gear { get; }=new();
        internal Entity PlaceEquipment(ModelAsset item,string[] textures,string library,Matrix4x4 transform)
        {
            var palette=textures.Select(t=>Material(new(t,t,""),item.Id,sourceDirectory:library)).ToArray();
            if(palette.Length!=item.Submeshes.Length)throw new InvalidDataException(item.Id);
            return Gear[item.Id]=Place(item.Id,Mesh(item),palette,transform);
        }
    }
}

namespace Cod4.Campaign
{
    internal sealed partial class Drill
    {
        Entity? g36,usp,fruit,mp5;
        readonly Entity?[] flashItems=new Entity?[4];
        public static void LoadEquipment(string project,PlayWorld? world,WorldCollision collision,string kit)
        {
            var path=Path.Combine(project,"private","fng-"+kit);
            var manifest=JsonSerializer.Deserialize<Dictionary<string,Equipment>>(
                File.ReadAllText(Path.Combine(path,"equipment.json")))!;
            foreach(var (key,info) in manifest)
            {
                if(info.Id!=key+".model" || key is not ("mesa" or "g36" or "usp" or "fruta" or
                    "escada" or "topo" or "carro" or "roda" or "mp5" or "caixa" or "flash" or "corda"))
                    throw new InvalidDataException(key);
                bool solid=key is "mesa" or "carro" or "roda" or "caixa";
                if(world==null && !solid)continue;
                using var file=File.OpenRead(Path.Combine(path,info.Id));
                if(Convert.ToHexString(SHA256.HashData(file))!=info.Hash)throw new InvalidDataException(info.Id);
                file.Position=0;
                using var mesh=(ModelAsset)PackagedAssetBinarySerializer.Deserialize(file);
                if(file.Length!=file.Position || mesh.Id!=info.Id ||
                    mesh.RuntimeAssetId!=RuntimeAssetIdGenerator.Generate(mesh.Id))throw new InvalidDataException(info.Id);
                for(int i=0;i<mesh.Positions.Length;i++)
                {
                    var p=mesh.Positions[i];
                    mesh.Positions[i]=new(p.X*Scale,p.Z*Scale,-p.Y*Scale);
                    var n=mesh.Normals![i];
                    mesh.Normals[i]=new(n.X,n.Z,-n.Y);
                }
                bool first=true;
                void Instance(float x,float y,float z,float yaw=0,float roll=0)
                {
                    var transform=Matrix4x4.CreateRotationX(roll*Rad)*Matrix4x4.CreateRotationY(yaw*Rad)
                        *Matrix4x4.CreateTranslation(V(Map(x,y,z)));
                    if(solid)
                    {
                        Vector3 Vertex(int index)=>Vector3.Transform(V(mesh.Positions[mesh.Indices32[index]]),transform);
                        for(int i=0;i<mesh.Indices32.Length;i+=3)
                            collision.Add(new PlayTriangle(Vertex(i),Vertex(i+1),Vertex(i+2),mesh.Id,key));
                    }
                    if(world==null)return;
                    if(first)world.PlaceEquipment(mesh,info.Textures,Prepare.Library(project),transform);
                    else world.CreateInstance(info.Id,transform);
                    first=false;
                }
                switch(key)
                {
                    case "mesa": Instance(3176,-768,4,-90);Instance(3260,-768,4,-90);break;
                    case "carro": Instance(2076,-1457.9f,-.5f,165);break;
                    case "roda":
                        Instance(2020.56f,-1465.82f,11.5f,165);
                        Instance(2112.81f,-1490.54f,11.5f,165);
                        Instance(2032.08f,-1422.84f,11.5f,165,-180);
                        Instance(2124.32f,-1447.55f,11.5f,165,-180);
                        break;
                    case "escada": foreach(int height in new[]{77,277,477})Instance(349,-956,height);break;
                    case "topo": Instance(349,-956,477);break;
                    case "corda": Instance(128,-605.5f,164);break;
                    case "mp5": Instance(119.1f,-974.4f,515.5f,97.6f,90);break;
                    case "caixa":
                        Instance(113.6f,-993.1f,485,93.3f);
                        Instance(193.6f,-1011.4f,485,177.25f);
                        break;
                    default:Instance(0,0,0);break;
                }
            }
        }

        void FindEquipment(PlayWorld? world)
        {
            if(world==null)return;
            g36=world.Gear["g36.model"];
            usp=world.Gear["usp.model"];
            fruit=world.Gear["fruta.model"];
            mp5=world.Gear["mp5.model"];
            for(int i=0;i<flashes.Length;i++)
            {
                var item=flashes[i];
                var mesh=flashItems[i]=i==0?world.Gear["flash.model"]:
                    world.CreateInstance("flash.model",Matrix4x4.Identity);
                mesh.LocalPosition=item.Point;
                var q=Quaternion.CreateFromAxisAngle(Vector3.UnitY,item.Yaw*Rad)
                    *Quaternion.CreateFromAxisAngle(Vector3.UnitZ,-item.Pitch*Rad)
                    *Quaternion.CreateFromAxisAngle(Vector3.UnitX,item.Roll*Rad);
                mesh.LocalOrientation=new(q.X,q.Y,q.Z,q.W);
            }
            Set(g36,Map(3167.9f,-776.4f,39),183.1f,90);
            Set(usp,Map(3229.7f,-773.7f,39),151.4f,90);
            Set(fruit,Map(3508,-1068.5f,54),37.925f,-14.4003f);
            static void Set(Entity mesh,float3 p,float yaw,float roll)
            {
                mesh.LocalPosition=p;
                var q=Quaternion.CreateFromYawPitchRoll(yaw*Rad,roll*Rad,0);
                mesh.LocalOrientation=new(q.X,q.Y,q.Z,q.W);
            }
        }

        void DrawEquipment(float3 eye)
        {
            if(g36==null || usp==null || fruit==null)return;
            bool armed=clip+reserve>0;
            g36.LayerMask=(ushort)(usingSidearm && !hasMp5?0:1);
            usp.LayerMask=(ushort)(usingSidearm || stage==Stage.Sidearm?1:0);
            fruit.LayerMask=(ushort)(hasSidearm && stage<Stage.Exit?1:0);
            if(!armed)return;
            var held=usingSidearm?usp:hasMp5?mp5!:g36;
            if(Throwing || stage==Stage.Rappelling || player.Locomotion is helengine.character.runtime.VolumeLocomotion { Climbing:true })
            {
                held.LayerMask=0;
                return;
            }
            held.LayerMask=1;
            // Bind-space models, approximate camera grip. No authored hand or reload animation here.
            var look=Quaternion.CreateFromAxisAngle(Vector3.UnitY,player.Yaw)
                    *Quaternion.CreateFromAxisAngle(Vector3.UnitZ,player.Pitch);
            float down=usingSidearm?2.3f:float.Lerp(7.8f,4.3f,ADS);
            float right=usingSidearm?1.9f:float.Lerp(6.3f,0,ADS);
            var offset=Vector3.Transform(new Vector3(usingSidearm?22:26,-down,right)*Scale,look);
            held.LocalPosition=eye+new float3(offset.X,offset.Y,offset.Z);
            held.LocalOrientation=new(look.X,look.Y,look.Z,look.W);
        }
    }
}
