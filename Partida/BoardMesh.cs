using helengine.files;

namespace helengine.demake.play;

public sealed partial class PlayWorld
{
    internal Entity BrushFace(string material,int start,int length,int minTriangles)
    {
        var row=Read<Level>(Path.Combine(root,"level.json")).Surfaces.Single(r=>r.Name==material);
        using var raw=Load<ModelAsset>(new(row.Model,row.Model,""));
        if(start<0 || start+length>raw.Positions.Length)throw new InvalidDataException(row.Name);
        // Static HELE surfaces batch brushes by paint. Retain only this hinge's triangles.
        int kept=0;
        for(int i=0;i<raw.Indices32.Length;i+=3)
        {
            bool match=true;
            for(int k=i;k<i+3;k++)match&=raw.Indices32[k]>=start && raw.Indices32[k]<start+length;
            if(match)kept++;
            else
                raw.Indices32[i+1]=raw.Indices32[i+2]=raw.Indices32[i];
        }
        if(kept<minTriangles)throw new InvalidDataException($"Isolated {kept} triangles of {material}");
        for(int i=0;i<raw.Positions.Length;i++)if(i<start || i>=start+length)raw.Positions[i]=default;
        TransformLevelMesh(raw);
        return DrawLevelMesh(raw,row.Texture,row.Name);
    }
}
