using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using helengine;
using helengine.files;
using helengine.demake.windows;

namespace Cod4.Campaign;

internal sealed record Equipment(string Id,string Hash,string[] Textures);

internal static class Prepare
{
    const string ZoneHash="13869EA2FB2F2F675474FF24AF69A4CEEEB4A7625C7CA812A89C7135B81FCFF2";
    public static string Library(string project)=>Path.GetFullPath(Path.Combine(project,
        "../demake-harness/output/private/windows-20261226/cod4/hele"));
    static byte[] ReadZone(string source,int length,string digest)
    {
        using var input=File.OpenRead(source);
        byte[] header=new byte[12];
        input.ReadExactly(header);
        if(!header.AsSpan(0,8).SequenceEqual("IWffu100"u8) || BitConverter.ToInt32(header,8)!=5)
            throw new InvalidDataException("Expected PC IWffu100 v5");
        using var stream=new ZLibStream(input,CompressionMode.Decompress);
        var zone=new byte[length];
        stream.ReadExactly(zone);
        if(stream.ReadByte()!=-1 || Convert.ToHexString(SHA256.HashData(zone))!=digest)
            throw new InvalidDataException("Wrong zone revision "+Path.GetFileName(source));
        return zone;
    }

    public static void ConvertObjects(string source,string output,string project,string group)
    {
        CheckReader();
        var zone=ReadZone(source,135666232,ZoneHash);
        if(Path.Exists(output))throw new IOException("Expected new output folder");
        var library=Library(project);
        using var sourceManifest=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(library,"library.json")));
        string Texture(string key)
        {
            var detail=sourceManifest.RootElement.GetProperty("records").EnumerateArray().Single(e=>
                e.GetProperty("source").GetString()!.EndsWith("/images/"+key+".iwi",StringComparison.Ordinal)).GetProperty("detail");
            string id=detail.GetProperty("Id").GetString()!;
            using var image=File.OpenRead(Path.Combine(library,id));
            if(Convert.ToHexString(SHA256.HashData(image))!=detail.GetProperty("sha256").GetString())
                throw new InvalidDataException("Changed HELE texture "+id);
            return id;
        }
        var result=new Dictionary<string,Equipment>();
        void Add(int nameOffset,string name,string id,int faces,params string[] images)
        {
            using var asset=WindowsLibrary.ReadIw3Rigid(zone,nameOffset,name,id+".model");
            if(asset.Indices32.Length!=3*faces || asset.Submeshes.Length!=images.Length)
                throw new InvalidDataException("Unexpected model statistics "+name);
            using var memory=new MemoryStream();
            EditorAssetBinarySerializer.Serialize(memory,asset);
            memory.Position=0;
            using var verify=(ModelAsset)PackagedAssetBinarySerializer.Deserialize(memory);
            if(memory.Position!=memory.Length || verify.Id!=asset.Id || verify.RuntimeAssetId!=asset.RuntimeAssetId ||
                !asset.Positions.SequenceEqual(verify.Positions) || !asset.TexCoords.SequenceEqual(verify.TexCoords) ||
                !asset.Indices32.SequenceEqual(verify.Indices32))throw new InvalidDataException("HELE readback "+id);
            result[id]=new(asset.Id,Convert.ToHexString(SHA256.HashData(memory.ToArray())),images.Select(Texture).ToArray());
            Directory.CreateDirectory(output);
            using var file=File.Open(Path.Combine(output,asset.Id),FileMode.CreateNew);
            memory.WriteTo(file);
            Console.WriteLine($"{asset.Id} vertices={asset.Positions.Length} triangles={faces} surfaces={images.Length}");
        }
        if(group=="--prepare-bridge")
        {
            Add(258118,"com_drop_rope","corda",1186,"com_fastrope_clr");
        }
        else if(group=="--prepare-course")
        {
            Add(4062814,"com_plasticcase_beige_big","caixa",2388,"plastic_case_big_green_col");
            zone=ReadZone(Path.Combine(Path.GetDirectoryName(source)!,"common.ff"),98588728,
                "074C0F982D91CAD100F2A59CA26EEF7BCF616B66345076B043DCDCEC76420DE7");
            Add(27896260,"weapon_m84_flashbang_grenade","flash",256,"m84_flashbang_col");
        }
        else if(group=="--prepare-yard")
        {
            Add(69283,"com_steel_ladder","escada",296,"steel_ladder_col");
            Add(112568,"com_steel_ladder_top","topo",228,"steel_ladder_col");
            Add(34119802,"vehicle_small_wagon_green_destructible","carro",3424,
                "small_hatchback_wagon_green_col","small_hatchback_wagon_white_col","car_engine_col");
            Add(34545091,"vehicle_small_wagon_green_wheel_lf","roda",222,
                "small_hatchback_wagon_green_col","small_hatchback_wagon_white_col");
            Add(8403789,"weapon_mp5","mp5",988,"weapon_mp5_c","weapon_mp5_c");
        }
        else
        {
            Add(901172,"com_folding_table","mesa",568,"folding_table_color","folding_table_color");
            Add(7051031,"weapon_g36","g36",1170,"weapon_g36_col","weapon_g36_col","weapon_g36_scope_col");
            Add(9024790,"weapon_usp","usp",666,"weapon_usp_c","weapon_peq6_col");
            Add(25692614,"me_fruit_watermelon_oblong","fruta",264,"watermelon_col");
        }
        File.WriteAllText(Path.Combine(output,"equipment.json"),JsonSerializer.Serialize(result));
    }

    static void CheckReader()
    {
        var bytes=new byte[220+2+35+56+96+12+6];
        void I(int o,int i)=>BitConverter.TryWriteBytes(bytes.AsSpan(o),i);
        void F(int o,float f)=>BitConverter.TryWriteBytes(bytes.AsSpan(o),f);
        foreach(int p in new[]{0,8,24,28,32})I(p,-1);
        bytes[4]=bytes[5]=bytes[6]=bytes[44]=bytes[196]=1;
        F(184,1);F(188,1);bytes[220]=(byte)'x';
        int s=257;
        bytes[s+2]=3;bytes[s+4]=1;
        I(s+12,-1);I(s+28,-1);I(s+32,1);I(s+36,-1);
        F(s+56+32,1);F(s+56+64+4,1);bytes[s+56+96+2]=3;
        bytes[^4]=1;bytes[^2]=2;
        using var mesh=WindowsLibrary.ReadIw3Rigid(bytes,220,"x","x.model");
        if(mesh.Positions.Length!=3 || mesh.Indices32[2]!=2)throw new InvalidDataException("Synthetic rigid surface");
        void Reject(byte[] damaged)
        {
            try { using var invalid=WindowsLibrary.ReadIw3Rigid(damaged,220,"x","x.model"); }
            catch(InvalidDataException){return;}
            throw new InvalidOperationException("Corrupt XModel was accepted");
        }
        Reject(bytes[..^1]);
        bytes[^2]=3;Reject(bytes);bytes[^2]=2;
        I(s+12,unchecked((int)0x80000001));Reject(bytes);I(s+12,-1);
        F(s+56,float.NaN);Reject(bytes);
        Console.WriteLine("IW3_RIGID_CHECKS_OK");
    }
}
