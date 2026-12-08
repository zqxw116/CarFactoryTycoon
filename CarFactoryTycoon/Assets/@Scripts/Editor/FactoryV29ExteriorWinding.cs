using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Corrects verified inverted shells in the v29 factory environment when Unity imports the FBX.
// Re-audit changed source topology before updating the reviewed component and triangle counts.
internal sealed class FactoryV29ExteriorWinding : AssetPostprocessor
{
    private const string Art = "Assets/@Resource/Models/Factory/Factory_V29_Art/";

    private sealed class Repair
    {
        internal int Components;
        internal int Triangles;
        internal int Conflicts;
        internal List<int>[] Faces;
        internal List<int> ReversedNormals;
    }

    private static Repair Inspect(Mesh mesh)
    {
        var vs=mesh.vertices;
        var weld=new System.Collections.Generic.Dictionary<Vector3Int,int>();
        var vi=new int[vs.Length];
        for(int i=0;i<vi.Length;i++) {
            var v=vs[i];
            var key=new Vector3Int(Mathf.RoundToInt(v.x*100000),Mathf.RoundToInt(v.y*100000),Mathf.RoundToInt(v.z*100000));
            int ix;
            if(!weld.TryGetValue(key,out ix)) { ix=weld.Count; weld.Add(key,ix); }
            vi[i]=ix;
        }
        var subIndices=new int[mesh.subMeshCount][];
        int n=0;
        for(int i=0;i<mesh.subMeshCount;i++) {
            subIndices[i]=mesh.GetTopology(i)==MeshTopology.Triangles?mesh.GetIndices(i):new int[0];
            n+=subIndices[i].Length/3;
        }
        if (n == 0) return null;
        var edges=new System.Collections.Generic.Dictionary<long,int[]>();
        var parents=new int[n];
        for(int i=0;i<n;i++)parents[i]=i;
        System.Func<int,int> find=(i)=>{while(parents[i]!=i){parents[i]=parents[parents[i]];i=parents[i];}return i;};
        System.Action<int,int,int> edge=(a,b,t)=>{
            long key=((long)System.Math.Min(a,b)<<32)|(uint)System.Math.Max(a,b);
            int[] s;
            if(!edges.TryGetValue(key,out s)){edges.Add(key,new[]{t,1,a<b?1:-1});return;}
            int rt=find(t),rs=find(s[0]);if(rt!=rs)parents[rt]=rs;
            s[1]++;s[2]+=a<b?1:-1;
        };
        int tri=0;
        foreach(var sub in subIndices)for(int i=0;i<sub.Length;i+=3,tri++){
            int a=vi[sub[i]],b=vi[sub[i+1]],c=vi[sub[i+2]];
            edge(a,b,tri);edge(b,c,tri);edge(c,a,tri);
        }
        var broken=new bool[n];
        foreach(var s in edges.Values)if(s[1]!=2||s[2]!=0)broken[find(s[0])]=true;
        var vol=new double[n];var absV=new double[n];var cc=new int[n];var bounds=new Bounds[n];var pivot=new Vector3[n];
        tri=0;
        foreach(var sub in subIndices)for(int i=0;i<sub.Length;i+=3,tri++){
            int t=find(tri);
            var a=vs[sub[i]]; var b=vs[sub[i+1]]; var c=vs[sub[i+2]];
            if(cc[t]++==0){bounds[t]=new Bounds(a,Vector3.zero);pivot[t]=a;}
            bounds[t].Encapsulate(a); bounds[t].Encapsulate(b); bounds[t].Encapsulate(c);
            a-=pivot[t];b-=pivot[t];c-=pivot[t];
            double signed=(double)a.x*((double)b.y*c.z-(double)b.z*c.y)+(double)a.y*((double)b.z*c.x-(double)b.x*c.z)+(double)a.z*((double)b.x*c.y-(double)b.y*c.x);
            vol[t]+=signed; absV[t]+=Math.Abs(signed);
        }
        var pos=new System.Collections.Generic.List<int>();
        var neg=new System.Collections.Generic.List<int>();
        for(int t=0;t<n;t++) {
            if(cc[t]==0)continue;
            if(broken[t]||Math.Abs(vol[t])<=Math.Max(1e-16,absV[t]*1e-6))continue;
            if(vol[t]>0){pos.Add(t);}else neg.Add(t);
        }
        if (neg.Count == 0) return null;
        var selected=new bool[n]; int selectedCount=0;
        foreach(var t in neg) {
            bool inside=false;
            foreach(var p in pos)if(bounds[p].Contains(bounds[t].min)&&bounds[p].Contains(bounds[t].max)){inside=true;break;}
            if (inside) continue;
            selected[t]=true;selectedCount++;
        }
        if (selectedCount == 0) return null;
        var normal=mesh.normals;var dot=new float[vi.Length];var flipped=new bool[vi.Length];var kept=new bool[vi.Length];
        var flips=new System.Collections.Generic.List<int>[subIndices.Length];
        int flippedTris=0;tri=0;
        for(int j=0;j<subIndices.Length;j++){
            var sub=subIndices[j];flips[j]=new System.Collections.Generic.List<int>();
            for(int i=0;i<sub.Length;i+=3,tri++){
                int a=sub[i],b=sub[i+1],c=sub[i+2];
                if(!selected[find(tri)]){kept[a]=kept[b]=kept[c]=true;continue;}
                flips[j].Add(i/3);flippedTris++;flipped[a]=flipped[b]=flipped[c]=true;
                if(normal.Length==0)continue;
                var face=Vector3.Cross(vs[b]-vs[a],vs[c]-vs[a]).normalized;
                dot[a]+=Vector3.Dot(face,normal[a]);dot[b]+=Vector3.Dot(face,normal[b]);dot[c]+=Vector3.Dot(face,normal[c]);
            }
        }
        int conflicts=0;var reverse=new System.Collections.Generic.List<int>();
        for(int i=0;i<vi.Length;i++)if(flipped[i]){if(kept[i])conflicts++;if(dot[i]>0.0001f)reverse.Add(i);}

        return new Repair
        {
            Components = selectedCount,
            Triangles = flippedTris,
            Conflicts = conflicts,
            Faces = flips,
            ReversedNormals = reverse
        };
    }

    private static void Apply(Mesh mesh, Repair repair)
    {
        const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
        for (int sub = 0; sub < repair.Faces.Length; sub++)
        {
            if (repair.Faces[sub].Count == 0) continue;
            int[] indices = mesh.GetIndices(sub, false);
            foreach (int face in repair.Faces[sub])
            {
                int start = face * 3;
                int previousSecond = indices[start + 1];
                indices[start + 1] = indices[start + 2];
                indices[start + 2] = previousSecond;
            }
            int indexStart = mesh.GetSubMesh(sub).indexStart;
            if (mesh.indexFormat == IndexFormat.UInt16)
                mesh.SetIndexBufferData(Array.ConvertAll(indices, index => (ushort)index), 0, indexStart, indices.Length, flags);
            else
                mesh.SetIndexBufferData(indices, 0, indexStart, indices.Length, flags);
        }

        if (repair.ReversedNormals.Count == 0) return;
        var normals = mesh.normals;
        var tangents = mesh.tangents;
        foreach (int index in repair.ReversedNormals)
        {
            normals[index] = -normals[index];
            if (tangents.Length != 0) tangents[index].w = -tangents[index].w;
        }
        mesh.normals = normals;
        if (tangents.Length != 0) mesh.tangents = tangents;
    }

    private void OnPostprocessModel(GameObject model)
    {
        if (!Imported.TryGetValue(assetPath, out var targets)) return;
        var meshes = new HashSet<Mesh>();
        foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh != null) meshes.Add(filter.sharedMesh);
        foreach (var mesh in meshes)
        {
            if (!targets.TryGetValue(mesh.name, out var expected)) continue;
            var repair = Inspect(mesh);
            if (repair == null) continue;
            if (!Matches(repair, expected))
            {
                context.LogImportWarning($"Skipped winding repair for {mesh.name}: geometry differs from the audited mesh.");
                continue;
            }
            Apply(mesh, repair);
        }
    }

    public override uint GetVersion() => 1;

    private static bool Matches(Repair repair, (int Components, int Triangles, int Normals) expected)
    {
        return repair.Conflicts == 0 && repair.Components == expected.Components &&
               repair.Triangles == expected.Triangles && repair.ReversedNormals.Count == expected.Normals;
    }

    private static readonly Dictionary<string, Dictionary<string, (int, int, int)>> Imported =
        new Dictionary<string, Dictionary<string, (int, int, int)>>(StringComparer.Ordinal)
    {
        [Art + "Factory_V29_CeilingServices.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Duct_Rod.030"] = (1, 108, 120),
            ["Duct_Rod.045"] = (1, 108, 120),
            ["LED_Housing_Detail.016"] = (1, 108, 216),
            ["LED_Housing_Detail.017"] = (1, 108, 216),
            ["LED_Housing_Detail.018"] = (1, 108, 216),
            ["LED_Housing_Detail.019"] = (1, 108, 216),
            ["LED_Housing_Detail.020"] = (1, 108, 216),
            ["LED_Housing_Detail.021"] = (1, 108, 216),
            ["LED_Housing_Detail.022"] = (1, 108, 216),
            ["LED_Housing_Detail.023"] = (1, 108, 216),
            ["LED_Housing_Detail.024"] = (1, 108, 216),
            ["LED_Housing_Detail.025"] = (1, 108, 216),
            ["LED_Housing_Detail.026"] = (1, 108, 216),
            ["LED_Housing_Detail.027"] = (1, 108, 216),
            ["LED_Housing_Detail.028"] = (1, 108, 216),
            ["LED_Housing_Detail.029"] = (1, 108, 216),
            ["LED_Housing_Detail.030"] = (1, 108, 216),
            ["LED_Housing_Detail.031"] = (1, 108, 216),
            ["LED_Light_Strip.032"] = (1, 108, 216),
            ["LED_Light_Strip.033"] = (1, 108, 216),
            ["LED_Light_Strip.038"] = (1, 108, 216),
            ["LED_Light_Strip.039"] = (1, 108, 216),
            ["LED_Light_Strip.040"] = (1, 108, 216),
            ["LED_Light_Strip.041"] = (1, 108, 216),
            ["LED_Light_Strip.046"] = (1, 108, 216),
            ["LED_Light_Strip.047"] = (1, 108, 216),
            ["LED_Light_Strip.048"] = (1, 108, 216),
            ["LED_Light_Strip.049"] = (1, 108, 216),
            ["LED_Light_Strip.054"] = (1, 108, 216),
            ["LED_Light_Strip.055"] = (1, 108, 216),
            ["LED_Light_Strip.056"] = (1, 108, 216),
            ["LED_Light_Strip.057"] = (1, 108, 216),
            ["LED_Light_Strip.062"] = (1, 108, 216),
            ["LED_Light_Strip.063"] = (1, 108, 216),
            ["Secondary_Roof_Bridging.016"] = (1, 108, 216),
            ["Secondary_Roof_Bridging.031"] = (1, 108, 216),
            ["Skylight_Crossbar.031"] = (1, 108, 216),
            ["Skylight_Pane.030"] = (1, 108, 120),
            ["Skylight_Pane.045"] = (1, 108, 120),
            ["Tile_CeilingServices_000"] = (5, 540, 888),
            ["Tile_CeilingServices_001"] = (4, 432, 864),
            ["Tile_CeilingServices_002"] = (7, 756, 1512),
            ["Tile_CeilingServices_003"] = (6, 648, 1104),
            ["Tile_CeilingServices_004"] = (3, 324, 648),
            ["Tile_CeilingServices_005"] = (9, 972, 1752),
            ["Tile_CeilingServices_006"] = (5, 540, 792),
            ["Tile_CeilingServices_008"] = (3, 324, 648),
            ["Tile_CeilingServices_009"] = (3, 324, 648),
            ["Tile_CeilingServices_010"] = (3, 324, 648),
            ["Tile_CeilingServices_011"] = (3, 324, 648),
            ["Tile_CeilingServices_012"] = (2, 216, 432),
            ["Tile_CeilingServices_016"] = (2, 216, 240),
            ["Tile_CeilingServices_017"] = (2, 216, 240),
            ["Tile_CeilingServices_018"] = (2, 216, 240),
            ["Tile_CeilingServices_019"] = (2, 216, 240),
            ["Tile_CeilingServices_020"] = (2, 216, 240),
            ["Tile_CeilingServices_021"] = (2, 216, 240),
            ["Tile_CeilingServices_022"] = (3, 324, 456),
            ["Tile_CeilingServices_023"] = (5, 540, 888),
            ["Tile_CeilingServices_024"] = (5, 540, 888),
            ["Tile_CeilingServices_028"] = (2, 216, 240),
            ["Tile_CeilingServices_030"] = (2, 216, 432),
            ["Tile_CeilingServices_031"] = (2, 216, 240),
            ["Tile_CeilingServices_033"] = (2, 216, 432),
            ["Tile_CeilingServices_034"] = (2, 216, 240),
            ["Tile_CeilingServices_038"] = (2, 216, 240),
            ["Tile_CeilingServices_042"] = (2, 216, 240),
            ["Tile_CeilingServices_044"] = (2, 216, 432),
            ["Tile_CeilingServices_045"] = (2, 216, 240),
            ["Tile_CeilingServices_047"] = (2, 216, 432),
            ["Tile_CeilingServices_048"] = (2, 216, 240),
            ["Tile_CeilingServices_052"] = (2, 216, 240),
            ["Tile_CeilingServices_056"] = (2, 216, 240),
            ["Tile_CeilingServices_058"] = (2, 216, 432),
            ["Tile_CeilingServices_059"] = (2, 216, 240),
            ["Tile_CeilingServices_061"] = (2, 216, 432),
            ["Tile_CeilingServices_062"] = (2, 216, 240),
            ["Tile_CeilingServices_066"] = (2, 216, 240),
            ["Tile_CeilingServices_070"] = (2, 216, 240),
            ["Tile_CeilingServices_072"] = (2, 216, 432),
            ["Tile_CeilingServices_073"] = (2, 216, 240),
            ["Tile_CeilingServices_075"] = (2, 216, 432),
            ["Tile_CeilingServices_076"] = (2, 216, 240),
            ["Tile_CeilingServices_080"] = (2, 216, 240),
            ["Tile_CeilingServices_084"] = (3, 324, 360),
            ["Tile_CeilingServices_086"] = (3, 324, 360),
            ["Tile_CeilingServices_088"] = (3, 324, 360),
            ["Tile_CeilingServices_090"] = (3, 324, 360),
            ["Tile_CeilingServices_092"] = (2, 216, 240),
            ["Tile_CeilingServices_104"] = (3, 324, 360),
            ["Tile_CeilingServices_107"] = (3, 324, 360),
            ["Tile_CeilingServices_109"] = (3, 324, 360),
            ["Tile_CeilingServices_111"] = (2, 216, 240),
            ["Tile_CeilingServices_117"] = (3, 324, 648),
            ["Tile_CeilingServices_118"] = (3, 324, 360),
            ["Tile_CeilingServices_119"] = (3, 324, 648),
            ["Tile_CeilingServices_121"] = (3, 324, 360),
            ["Tile_CeilingServices_122"] = (3, 324, 360),
            ["Tile_CeilingServices_123"] = (3, 324, 648),
            ["Tile_CeilingServices_124"] = (3, 324, 360),
            ["Tile_CeilingServices_125"] = (3, 324, 648),
            ["Tile_CeilingServices_126"] = (2, 216, 240),
            ["Tile_CeilingServices_127"] = (1, 108, 216),
            ["Tile_CeilingServices_129"] = (3, 324, 648),
            ["Tile_CeilingServices_130"] = (3, 324, 360),
            ["Tile_CeilingServices_131"] = (3, 324, 648),
            ["Tile_CeilingServices_132"] = (3, 324, 360),
            ["Tile_CeilingServices_133"] = (3, 324, 360),
            ["Tile_CeilingServices_134"] = (3, 324, 360),
            ["Tile_CeilingServices_135"] = (2, 216, 240),
            ["Tile_CeilingServices_136"] = (1, 108, 216),
        },
        [Art + "Factory_V29_CellFixtures_Lane01.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["HMI_Bezel.026"] = (1, 108, 216),
            ["HMI_Bezel.027"] = (1, 108, 216),
            ["HMI_Bezel.032"] = (1, 108, 216),
            ["HMI_Bezel.033"] = (1, 108, 216),
            ["Tile_CellFixtures_Lane01_000"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane01_001"] = (9, 972, 1944),
            ["Tile_CellFixtures_Lane01_002"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_003"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane01_004"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_005"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane01_006"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane01_007"] = (9, 972, 1944),
            ["Tile_CellFixtures_Lane01_008"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_009"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane01_010"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_011"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane01_012"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane01_013"] = (17, 1836, 3672),
            ["Tile_CellFixtures_Lane01_014"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane01_015"] = (4, 432, 416),
            ["Tile_CellFixtures_Lane01_016"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_017"] = (18, 1944, 3888),
            ["Tile_CellFixtures_Lane01_018"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane01_019"] = (9, 972, 1944),
            ["Tile_CellFixtures_Lane01_020"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_021"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane01_022"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_023"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane01_024"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane01_025"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane01_026"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_027"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane01_028"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_029"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane01_030"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane01_031"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane01_032"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_033"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane01_034"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_035"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane01_036"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_037"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_038"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_039"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_040"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_041"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_042"] = (18, 1944, 3888),
            ["Tile_CellFixtures_Lane01_044"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_045"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane01_050"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane01_051"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane01_053"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_054"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane01_059"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane01_060"] = (17, 1836, 3672),
            ["Tile_CellFixtures_Lane01_062"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane01_063"] = (18, 1368, 1200),
            ["Tile_CellFixtures_Lane01_064"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane01_068"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_069"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane01_071"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_072"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane01_073"] = (1, 108, 216),
            ["Tile_CellFixtures_Lane01_077"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_078"] = (21, 2268, 4536),
            ["Tile_CellFixtures_Lane01_080"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_081"] = (15, 1620, 3240),
            ["Tile_CellFixtures_Lane01_083"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane01_084"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_085"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane01_090"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane01_091"] = (9, 684, 600),
        },
        [Art + "Factory_V29_CellFixtures_Lane02.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["HMI_Bezel.026"] = (1, 108, 216),
            ["HMI_Bezel.027"] = (1, 108, 216),
            ["HMI_Bezel.029"] = (1, 108, 216),
            ["HMI_Bezel.030"] = (1, 108, 216),
            ["HMI_Bezel.031"] = (1, 108, 216),
            ["Tile_CellFixtures_Lane02_000"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_001"] = (9, 972, 1944),
            ["Tile_CellFixtures_Lane02_002"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_003"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane02_004"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane02_005"] = (11, 1188, 2376),
            ["Tile_CellFixtures_Lane02_006"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_007"] = (9, 972, 1944),
            ["Tile_CellFixtures_Lane02_008"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_009"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane02_010"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane02_011"] = (11, 1188, 2376),
            ["Tile_CellFixtures_Lane02_012"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_013"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane02_014"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_015"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane02_016"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane02_017"] = (11, 1188, 2376),
            ["Tile_CellFixtures_Lane02_018"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_019"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane02_020"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_021"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane02_022"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane02_023"] = (11, 1188, 2376),
            ["Tile_CellFixtures_Lane02_024"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_025"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane02_026"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_027"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane02_028"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane02_029"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane02_030"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_031"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane02_032"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_033"] = (2, 216, 208),
            ["Tile_CellFixtures_Lane02_034"] = (3, 324, 648),
            ["Tile_CellFixtures_Lane02_035"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane02_036"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_037"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_038"] = (5, 540, 1080),
            ["Tile_CellFixtures_Lane02_039"] = (5, 540, 1080),
            ["Tile_CellFixtures_Lane02_040"] = (18, 1944, 3888),
            ["Tile_CellFixtures_Lane02_041"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane02_042"] = (1, 108, 216),
            ["Tile_CellFixtures_Lane02_043"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_044"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane02_049"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane02_051"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_052"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane02_057"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane02_058"] = (17, 1836, 3672),
            ["Tile_CellFixtures_Lane02_059"] = (13, 1404, 2808),
            ["Tile_CellFixtures_Lane02_060"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_061"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane02_065"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_066"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_067"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane02_072"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane02_074"] = (7, 756, 1512),
            ["Tile_CellFixtures_Lane02_075"] = (5, 540, 1080),
            ["Tile_CellFixtures_Lane02_076"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_077"] = (9, 684, 600),
            ["Tile_CellFixtures_Lane02_083"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane02_084"] = (9, 684, 600),
        },
        [Art + "Factory_V29_CellFixtures_Lane03.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Tile_CellFixtures_Lane03_000"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane03_001"] = (16, 1728, 3456),
            ["Tile_CellFixtures_Lane03_002"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane03_003"] = (4, 432, 416),
            ["Tile_CellFixtures_Lane03_004"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane03_005"] = (16, 1728, 3456),
            ["Tile_CellFixtures_Lane03_006"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane03_007"] = (20, 2160, 4320),
            ["Tile_CellFixtures_Lane03_008"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane03_009"] = (4, 432, 416),
            ["Tile_CellFixtures_Lane03_010"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane03_011"] = (22, 2376, 4752),
            ["Tile_CellFixtures_Lane03_012"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane03_013"] = (18, 1944, 3888),
            ["Tile_CellFixtures_Lane03_014"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane03_015"] = (4, 432, 416),
            ["Tile_CellFixtures_Lane03_016"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane03_017"] = (22, 2376, 4752),
            ["Tile_CellFixtures_Lane03_018"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane03_019"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane03_020"] = (30, 3240, 6480),
            ["Tile_CellFixtures_Lane03_021"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane03_022"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane03_023"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane03_024"] = (18, 1368, 1200),
            ["Tile_CellFixtures_Lane03_029"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane03_031"] = (30, 3240, 6480),
            ["Tile_CellFixtures_Lane03_032"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane03_033"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane03_034"] = (18, 1368, 1200),
            ["Tile_CellFixtures_Lane03_039"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane03_040"] = (18, 1368, 1200),
            ["Tile_CellFixtures_Lane03_041"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane03_045"] = (4, 432, 864),
        },
        [Art + "Factory_V29_CellFixtures_Lane04.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Tile_CellFixtures_Lane04_000"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane04_001"] = (18, 1944, 3888),
            ["Tile_CellFixtures_Lane04_002"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane04_003"] = (4, 432, 416),
            ["Tile_CellFixtures_Lane04_004"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane04_005"] = (22, 2376, 4752),
            ["Tile_CellFixtures_Lane04_006"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane04_007"] = (20, 2160, 4320),
            ["Tile_CellFixtures_Lane04_008"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane04_009"] = (4, 432, 416),
            ["Tile_CellFixtures_Lane04_010"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane04_011"] = (22, 2376, 4752),
            ["Tile_CellFixtures_Lane04_012"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane04_013"] = (16, 1728, 3456),
            ["Tile_CellFixtures_Lane04_014"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane04_015"] = (4, 432, 416),
            ["Tile_CellFixtures_Lane04_016"] = (6, 648, 1296),
            ["Tile_CellFixtures_Lane04_017"] = (16, 1728, 3456),
            ["Tile_CellFixtures_Lane04_018"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane04_019"] = (10, 1080, 2160),
            ["Tile_CellFixtures_Lane04_020"] = (30, 3240, 6480),
            ["Tile_CellFixtures_Lane04_022"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane04_023"] = (18, 1368, 1200),
            ["Tile_CellFixtures_Lane04_024"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane04_028"] = (4, 432, 864),
            ["Tile_CellFixtures_Lane04_030"] = (30, 3240, 6480),
            ["Tile_CellFixtures_Lane04_031"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane04_032"] = (18, 1368, 1200),
            ["Tile_CellFixtures_Lane04_033"] = (2, 216, 432),
            ["Tile_CellFixtures_Lane04_037"] = (8, 864, 1728),
            ["Tile_CellFixtures_Lane04_038"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane04_039"] = (12, 1296, 2592),
            ["Tile_CellFixtures_Lane04_040"] = (18, 1368, 1200),
            ["Tile_CellFixtures_Lane04_041"] = (2, 216, 432),
        },
        [Art + "Factory_V29_Floor.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Floor_Joint_X.022"] = (1, 12, 24),
            ["Floor_Joint_Y.013"] = (1, 12, 24),
            ["Floor_Joint_Y.014"] = (1, 12, 24),
            ["Floor_Joint_Y.024"] = (1, 12, 24),
            ["Floor_Joint_Y.025"] = (1, 12, 24),
            ["MainFloor_70x65.001"] = (1, 108, 216),
            ["Tile_Floor_001"] = (2, 24, 48),
            ["Tile_Floor_002"] = (2, 24, 48),
            ["Tile_Floor_003"] = (4, 48, 96),
            ["Tile_Floor_004"] = (3, 36, 72),
            ["Tile_Floor_006"] = (3, 36, 72),
            ["Tile_Floor_009"] = (2, 24, 48),
            ["Tile_Floor_010"] = (3, 36, 72),
            ["Tile_Floor_011"] = (2, 24, 48),
        },
        [Art + "Factory_V29_FloorMarkings.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Design_Sign.007"] = (1, 108, 216),
            ["Logistics_Walkway.005"] = (1, 12, 24),
            ["Main_Outer_Aisle.002"] = (1, 12, 24),
            ["Storage_Zone_Line.007"] = (1, 12, 24),
            ["Storage_Zone_Line.008"] = (1, 12, 24),
            ["Storage_Zone_Line.009"] = (1, 12, 24),
            ["Tile_FloorMarkings_000"] = (2, 24, 48),
            ["Tile_FloorMarkings_002"] = (2, 24, 48),
            ["Tile_FloorMarkings_007"] = (3, 36, 72),
            ["Tile_FloorMarkings_008"] = (2, 24, 48),
            ["Tile_FloorMarkings_009"] = (5, 60, 120),
            ["Tile_FloorMarkings_010"] = (5, 60, 120),
            ["Tile_FloorMarkings_011"] = (5, 60, 120),
            ["Tile_FloorMarkings_012"] = (5, 60, 120),
            ["Tile_FloorMarkings_013"] = (3, 324, 648),
            ["Tile_FloorMarkings_015"] = (3, 324, 648),
            ["Tile_FloorMarkings_017"] = (3, 324, 648),
            ["Tile_FloorMarkings_019"] = (3, 36, 72),
            ["Tile_FloorMarkings_020"] = (3, 36, 72),
            ["Tile_FloorMarkings_021"] = (3, 36, 72),
            ["Tile_FloorMarkings_022"] = (3, 36, 72),
            ["Tile_FloorMarkings_023"] = (5, 60, 120),
            ["Tile_FloorMarkings_024"] = (5, 60, 120),
            ["Tile_FloorMarkings_025"] = (5, 60, 120),
            ["Tile_FloorMarkings_026"] = (5, 60, 120),
            ["Tile_FloorMarkings_027"] = (5, 60, 120),
            ["Tile_FloorMarkings_028"] = (4, 48, 96),
            ["Tile_FloorMarkings_029"] = (4, 48, 96),
            ["Tile_FloorMarkings_030"] = (4, 48, 96),
            ["Tile_FloorMarkings_031"] = (4, 48, 96),
            ["Tile_FloorMarkings_032"] = (5, 60, 120),
            ["Tile_FloorMarkings_033"] = (3, 36, 72),
            ["Tile_FloorMarkings_034"] = (3, 36, 72),
            ["Tile_FloorMarkings_035"] = (3, 36, 72),
            ["Tile_FloorMarkings_036"] = (3, 36, 72),
            ["Tile_FloorMarkings_037"] = (5, 60, 120),
            ["Tile_FloorMarkings_038"] = (2, 24, 48),
            ["Tile_FloorMarkings_039"] = (2, 24, 48),
        },
        [Art + "Factory_V29_Forklift_Dock.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Warehouse receiving Lift_patolamp_chrome.001"] = (1, 28, 28),
        },
        [Art + "Factory_V29_Forklift_Supply.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Warehouse supply Lift_patolamp_chrome.001"] = (1, 28, 28),
        },
        [Art + "Factory_V29_InfeedStatic.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Design_Sign.007"] = (1, 108, 216),
            ["Feed_Cell_Observation_Frame.004"] = (1, 108, 216),
            ["Feed_Cell_Observation_Frame.005"] = (1, 108, 216),
            ["Feed_Cell_Post.004"] = (1, 108, 216),
            ["Feed_Cell_Post.005"] = (1, 108, 216),
            ["Infeed_Request_Console.001"] = (1, 108, 216),
            ["Infeed_Request_Console_Display.001"] = (1, 108, 120),
            ["Infeed_Request_Console_Handle.001"] = (1, 108, 216),
            ["Tile_InfeedStatic_000"] = (1, 108, 216),
            ["Tile_InfeedStatic_001"] = (2, 216, 432),
            ["Tile_InfeedStatic_003"] = (4, 48, 96),
            ["Tile_InfeedStatic_004"] = (4, 432, 864),
            ["Tile_InfeedStatic_005"] = (2, 216, 432),
            ["Tile_InfeedStatic_008"] = (3, 324, 648),
            ["Tile_InfeedStatic_009"] = (2, 216, 432),
            ["Tile_InfeedStatic_010"] = (1, 108, 216),
            ["Tile_InfeedStatic_011"] = (1, 108, 216),
            ["Tile_InfeedStatic_014"] = (2, 216, 432),
        },
        [Art + "Factory_V29_InspectionDriveStatic.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Design_Sign.007"] = (1, 108, 216),
            ["DriveGuard_Post.004"] = (1, 108, 216),
            ["DriveGuard_Post.006"] = (1, 108, 216),
            ["DriveTest_Console.001"] = (1, 108, 216),
            ["DriveTest_Console_Display.001"] = (1, 108, 120),
            ["DriveTest_Console_Door.001"] = (1, 108, 216),
            ["DriveTest_Console_Handle.001"] = (1, 108, 216),
            ["Tile_InspectionDriveStatic_001"] = (4, 432, 864),
            ["Tile_InspectionDriveStatic_003"] = (4, 432, 864),
        },
        [Art + "Factory_V29_InspectionScan.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Scan_Result_Terminal.001"] = (1, 108, 216),
            ["Scan_Result_Terminal_Handle.001"] = (1, 108, 216),
            ["Tile_InspectionScan_000"] = (7, 756, 1512),
            ["Tile_InspectionScan_001"] = (3, 324, 648),
            ["Tile_InspectionScan_002"] = (4, 432, 768),
            ["Tile_InspectionScan_004"] = (3, 324, 648),
            ["Tile_InspectionScan_006"] = (2, 216, 432),
        },
        [Art + "Factory_V29_InspectionWater.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Tile_InspectionWater_000"] = (1, 108, 216),
            ["Tile_InspectionWater_001"] = (29, 3132, 6264),
            ["Tile_InspectionWater_002"] = (25, 2700, 5400),
            ["Tile_InspectionWater_003"] = (2, 216, 432),
            ["Tile_InspectionWater_004"] = (2, 216, 432),
            ["Tile_InspectionWater_005"] = (6, 648, 1296),
            ["Tile_InspectionWater_006"] = (2, 216, 432),
            ["Tile_InspectionWater_007"] = (2, 216, 432),
            ["Tile_InspectionWater_008"] = (2, 216, 432),
            ["Tile_InspectionWater_009"] = (2, 216, 432),
            ["Tile_InspectionWater_010"] = (4, 432, 864),
            ["Tile_InspectionWater_011"] = (2, 216, 432),
            ["Tile_InspectionWater_012"] = (2, 216, 432),
            ["Tile_InspectionWater_013"] = (2, 216, 432),
            ["Tile_InspectionWater_014"] = (2, 216, 240),
            ["Tile_InspectionWater_015"] = (4, 432, 864),
            ["Tile_InspectionWater_020"] = (2, 216, 96),
        },
        [Art + "Factory_V29_OutfeedStatic.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Design_Sign.007"] = (1, 108, 216),
            ["Exit_Request_Interlock.002"] = (1, 108, 216),
            ["Exit_Request_Interlock.003"] = (1, 108, 216),
            ["Exit_Request_Interlock_Display.002"] = (1, 108, 120),
            ["Exit_Request_Interlock_Display.003"] = (1, 108, 120),
            ["Exit_Request_Interlock_Door.002"] = (1, 108, 216),
            ["Exit_Request_Interlock_Handle.002"] = (1, 108, 216),
            ["Exit_Request_Interlock_Handle.003"] = (1, 108, 216),
            ["Outfeed_Door_Guide.002"] = (1, 108, 216),
            ["Outside_Apron.001"] = (1, 108, 216),
            ["Tile_OutfeedStatic_001"] = (2, 216, 432),
            ["Tile_OutfeedStatic_002"] = (1, 108, 216),
            ["Tile_OutfeedStatic_003"] = (2, 216, 432),
            ["Tile_OutfeedStatic_004"] = (2, 216, 432),
            ["Tile_OutfeedStatic_008"] = (5, 60, 120),
        },
        [Art + "Factory_V29_Roof.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Column_Base.035"] = (1, 108, 216),
            ["Column_Base.036"] = (1, 108, 216),
            ["Column_Base.037"] = (1, 108, 216),
            ["Column_Base.038"] = (1, 108, 216),
            ["Column_Base.039"] = (1, 108, 216),
            ["Column_Base.040"] = (1, 108, 216),
            ["Column_Base.041"] = (1, 108, 216),
            ["Column_Base.042"] = (1, 108, 216),
            ["Column_Base.043"] = (1, 108, 216),
            ["Column_Base.050"] = (1, 108, 216),
            ["Column_Base.051"] = (1, 108, 216),
            ["Column_Base.052"] = (1, 108, 216),
            ["Column_Base.053"] = (1, 108, 216),
            ["Column_Base.054"] = (1, 108, 216),
            ["Column_Base.055"] = (1, 108, 216),
            ["Tile_Roof_001"] = (3, 324, 648),
            ["Tile_Roof_003"] = (3, 324, 648),
            ["Tile_Roof_005"] = (3, 324, 648),
            ["Tile_Roof_006"] = (4, 432, 864),
            ["Tile_Roof_007"] = (2, 216, 432),
            ["Tile_Roof_008"] = (4, 432, 864),
            ["Tile_Roof_010"] = (3, 324, 648),
            ["Tile_Roof_011"] = (3, 324, 648),
            ["Tile_Roof_012"] = (6, 648, 1296),
            ["Tile_Roof_015"] = (3, 324, 648),
            ["Tile_Roof_017"] = (3, 324, 648),
            ["Tile_Roof_019"] = (3, 324, 648),
            ["Tile_Roof_020"] = (4, 432, 864),
            ["Tile_Roof_021"] = (2, 216, 432),
            ["Tile_Roof_022"] = (4, 432, 864),
            ["Tile_Roof_024"] = (3, 324, 648),
            ["Tile_Roof_025"] = (3, 324, 648),
            ["Tile_Roof_026"] = (6, 648, 1296),
            ["Tile_Roof_029"] = (3, 324, 648),
            ["Tile_Roof_031"] = (3, 324, 648),
            ["Tile_Roof_033"] = (3, 324, 648),
            ["Tile_Roof_034"] = (5, 540, 1080),
            ["Tile_Roof_035"] = (2, 216, 432),
            ["Tile_Roof_036"] = (5, 540, 1080),
            ["Tile_Roof_037"] = (2, 216, 432),
            ["Tile_Roof_038"] = (4, 432, 864),
            ["Tile_Roof_039"] = (4, 432, 864),
            ["Tile_Roof_040"] = (7, 756, 1512),
            ["Tile_Roof_041"] = (2, 216, 432),
            ["Tile_Roof_042"] = (2, 216, 432),
            ["Tile_Roof_043"] = (6, 648, 1296),
            ["Tile_Roof_044"] = (2, 216, 432),
            ["Tile_Roof_045"] = (6, 648, 1296),
            ["Tile_Roof_046"] = (2, 216, 432),
            ["Tile_Roof_047"] = (6, 648, 1296),
            ["Tile_Roof_048"] = (8, 864, 1728),
            ["Tile_Roof_049"] = (4, 432, 864),
            ["Tile_Roof_050"] = (8, 864, 1728),
            ["Tile_Roof_051"] = (2, 216, 432),
            ["Tile_Roof_052"] = (6, 648, 1296),
            ["Tile_Roof_053"] = (6, 648, 1296),
            ["Tile_Roof_054"] = (12, 1296, 2592),
            ["Tile_Roof_055"] = (2, 216, 432),
            ["Tile_Roof_057"] = (3, 324, 648),
            ["Tile_Roof_059"] = (3, 324, 648),
            ["Tile_Roof_061"] = (3, 324, 648),
            ["Tile_Roof_062"] = (4, 432, 864),
            ["Tile_Roof_063"] = (2, 216, 432),
            ["Tile_Roof_064"] = (4, 432, 864),
            ["Tile_Roof_066"] = (3, 324, 648),
            ["Tile_Roof_067"] = (3, 324, 648),
            ["Tile_Roof_068"] = (6, 648, 1296),
            ["Tile_Roof_071"] = (3, 324, 648),
            ["Tile_Roof_073"] = (3, 324, 648),
            ["Tile_Roof_075"] = (3, 324, 648),
            ["Tile_Roof_076"] = (4, 432, 864),
            ["Tile_Roof_077"] = (2, 216, 432),
            ["Tile_Roof_078"] = (4, 432, 864),
            ["Tile_Roof_080"] = (3, 324, 648),
            ["Tile_Roof_081"] = (3, 324, 648),
            ["Tile_Roof_082"] = (6, 648, 1296),
            ["Truss_Diagonal.126"] = (1, 108, 216),
            ["Truss_Diagonal.143"] = (1, 108, 216),
            ["Truss_Diagonal.144"] = (1, 108, 216),
            ["Truss_Diagonal.161"] = (1, 108, 216),
            ["Truss_Diagonal.216"] = (1, 108, 216),
            ["Truss_Diagonal.233"] = (1, 108, 216),
            ["Truss_Diagonal.234"] = (1, 108, 216),
            ["Truss_Diagonal.251"] = (1, 108, 216),
        },
        [Art + "Factory_V29_Utilities.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Electrical_Switchgear.003"] = (1, 108, 216),
            ["Electrical_Switchgear.004"] = (1, 108, 216),
            ["Electrical_Switchgear_Display.003"] = (1, 108, 120),
            ["Electrical_Switchgear_Display.004"] = (1, 108, 120),
            ["Electrical_Switchgear_Door.003"] = (1, 108, 216),
            ["Electrical_Switchgear_Door.004"] = (1, 108, 216),
            ["Electrical_Switchgear_Handle.003"] = (1, 108, 216),
            ["Electrical_Switchgear_Handle.004"] = (1, 108, 216),
            ["Fire_Cabinet.001"] = (1, 108, 216),
            ["Fire_Cabinet.002"] = (1, 108, 216),
            ["Fire_Cabinet.006"] = (1, 108, 216),
            ["Fire_Hose_Box.005"] = (1, 108, 216),
            ["Fire_Hose_Window.004"] = (1, 108, 216),
            ["Fire_Hose_Window.005"] = (1, 108, 216),
            ["Fire_Hose_Window.006"] = (1, 108, 216),
            ["Fire_Hose_Window.007"] = (1, 108, 216),
            ["Overhead_Cable_Tray.010"] = (1, 108, 216),
            ["Rear_Equipment_Bank_08.001"] = (1, 108, 216),
            ["Rear_Equipment_Bank_08_Display.001"] = (1, 108, 120),
            ["Rear_Equipment_Bank_08_Door.001"] = (1, 108, 216),
            ["Tile_Utilities_012"] = (14, 1512, 3024),
            ["Tile_Utilities_013"] = (3, 324, 648),
            ["Tile_Utilities_014"] = (3, 324, 648),
            ["Tile_Utilities_015"] = (12, 1296, 2592),
            ["Tile_Utilities_016"] = (12, 1296, 2592),
            ["Tile_Utilities_017"] = (12, 1296, 2592),
            ["Tile_Utilities_018"] = (6, 648, 1296),
            ["Tile_Utilities_019"] = (2, 216, 432),
            ["Tile_Utilities_020"] = (14, 1512, 3024),
            ["Tile_Utilities_021"] = (3, 324, 648),
            ["Tile_Utilities_022"] = (3, 324, 648),
            ["Tile_Utilities_023"] = (12, 1296, 2592),
            ["Tile_Utilities_024"] = (12, 1296, 2592),
            ["Tile_Utilities_025"] = (12, 1296, 2592),
            ["Tile_Utilities_026"] = (6, 648, 1296),
            ["Tile_Utilities_027"] = (2, 216, 432),
            ["Tile_Utilities_029"] = (13, 1404, 2808),
            ["Tile_Utilities_030"] = (3, 324, 648),
            ["Tile_Utilities_031"] = (3, 324, 648),
            ["Tile_Utilities_032"] = (12, 1296, 2592),
            ["Tile_Utilities_033"] = (12, 1296, 2592),
            ["Tile_Utilities_034"] = (12, 1296, 2592),
            ["Tile_Utilities_035"] = (6, 648, 1296),
            ["Tile_Utilities_036"] = (2, 216, 432),
            ["Tile_Utilities_100"] = (2, 216, 432),
            ["Tile_Utilities_102"] = (10, 1080, 1200),
            ["Tile_Utilities_103"] = (53, 5724, 9528),
            ["Tile_Utilities_104"] = (60, 6480, 7200),
            ["Tile_Utilities_106"] = (1, 108, 216),
            ["Tile_Utilities_111"] = (1, 108, 216),
            ["Tile_Utilities_113"] = (1, 108, 216),
            ["Tile_Utilities_115"] = (3, 324, 648),
            ["Tile_Utilities_116"] = (3, 324, 648),
            ["Tile_Utilities_117"] = (3, 324, 648),
            ["Tile_Utilities_118"] = (3, 324, 360),
            ["Tile_Utilities_120"] = (12, 1296, 2592),
            ["Tile_Utilities_122"] = (5, 540, 1080),
            ["Tile_Utilities_123"] = (5, 540, 1080),
            ["Tile_Utilities_124"] = (5, 540, 1080),
            ["Tile_Utilities_125"] = (5, 540, 600),
            ["Tile_Utilities_127"] = (20, 2160, 4320),
            ["Tile_Utilities_131"] = (1, 108, 216),
            ["Tile_Utilities_134"] = (4, 432, 864),
            ["Tile_Utilities_136"] = (2, 216, 432),
            ["Tile_Utilities_137"] = (4, 432, 864),
            ["Utility_Junction.001"] = (1, 108, 216),
            ["Utility_Junction.002"] = (1, 108, 216),
            ["Utility_Junction.006"] = (1, 108, 216),
            ["Utility_Junction_Display.001"] = (1, 108, 120),
            ["Utility_Junction_Display.002"] = (1, 108, 120),
            ["Utility_Junction_Display.006"] = (1, 108, 120),
            ["Utility_Junction_Door.001"] = (1, 108, 216),
            ["Utility_Junction_Door.002"] = (1, 108, 216),
            ["Utility_Junction_Door.006"] = (1, 108, 216),
            ["Utility_Junction_Handle.001"] = (1, 108, 216),
            ["Utility_Junction_Handle.002"] = (1, 108, 216),
            ["Utility_Junction_Handle.006"] = (1, 108, 216),
            ["Vent_Fan_Blade.049"] = (1, 108, 216),
        },
        [Art + "Factory_V29_Walls.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Clerestory_Frame.070"] = (1, 108, 216),
            ["Clerestory_Frame.105"] = (1, 108, 216),
            ["Clerestory_Window.008"] = (1, 12, 24),
            ["Clerestory_Window.009"] = (1, 12, 24),
            ["Clerestory_Window.012"] = (1, 12, 24),
            ["Clerestory_Window.015"] = (1, 12, 24),
            ["FarWall.001"] = (1, 108, 216),
            ["FarWall_Sage.001"] = (1, 108, 216),
            ["Front_Door_Header.001"] = (1, 108, 216),
            ["Front_Wall_Side.002"] = (1, 108, 216),
            ["Front_Wall_Side.003"] = (1, 108, 216),
            ["High_Clerestory.014"] = (1, 108, 216),
            ["High_Clerestory.015"] = (1, 108, 216),
            ["High_Clerestory.016"] = (1, 108, 216),
            ["High_Clerestory.021"] = (1, 108, 216),
            ["High_Clerestory.022"] = (1, 108, 216),
            ["High_Clerestory.023"] = (1, 108, 216),
            ["Rear_Feed_Header.001"] = (1, 108, 216),
            ["Rear_Rail.021"] = (1, 108, 216),
            ["Rear_Rail.024"] = (1, 108, 216),
            ["Rear_Rail.033"] = (1, 108, 216),
            ["Rear_Rail.036"] = (1, 108, 216),
            ["Rear_Rail.039"] = (1, 108, 216),
            ["Rear_Wall_Side.002"] = (1, 108, 216),
            ["Rear_Wall_Side.003"] = (1, 108, 216),
            ["Rear_Window.007"] = (1, 12, 24),
            ["Rear_Window.008"] = (1, 12, 24),
            ["Rear_Window.011"] = (1, 12, 24),
            ["Rear_Window.012"] = (1, 12, 24),
            ["Rear_Window.013"] = (1, 12, 24),
            ["RightWall_CutawayToggle.001"] = (1, 108, 216),
            ["Tile_Walls_003"] = (2, 216, 432),
            ["Tile_Walls_004"] = (4, 432, 864),
            ["Tile_Walls_005"] = (9, 972, 1944),
            ["Tile_Walls_009"] = (2, 24, 48),
            ["Tile_Walls_010"] = (12, 1296, 2592),
            ["Tile_Walls_011"] = (2, 216, 432),
            ["Tile_Walls_012"] = (9, 972, 1944),
            ["Tile_Walls_015"] = (2, 24, 48),
            ["Tile_Walls_016"] = (12, 1296, 2592),
            ["Tile_Walls_017"] = (2, 216, 432),
            ["Tile_Walls_018"] = (3, 324, 648),
            ["Tile_Walls_020"] = (5, 540, 1080),
            ["Tile_Walls_023"] = (7, 756, 1512),
            ["Tile_Walls_026"] = (8, 864, 1728),
            ["Tile_Walls_028"] = (2, 24, 48),
            ["Tile_Walls_029"] = (11, 1188, 2376),
            ["Tile_Walls_030"] = (2, 216, 432),
            ["Tile_Walls_031"] = (9, 972, 1944),
            ["Tile_Walls_035"] = (6, 648, 1296),
            ["Tile_Walls_036"] = (8, 864, 1728),
            ["Tile_Walls_041"] = (16, 1728, 1920),
            ["Tile_Walls_042"] = (6, 648, 720),
            ["Tile_Walls_043"] = (24, 2592, 2880),
            ["Tile_Walls_044"] = (24, 2592, 2880),
            ["Tile_Walls_045"] = (24, 2592, 2880),
            ["Tile_Walls_046"] = (24, 2592, 2880),
            ["Tile_Walls_047"] = (11, 1188, 1320),
            ["Tile_Walls_048"] = (11, 1188, 1320),
            ["Tile_Walls_049"] = (19, 2052, 2280),
            ["Tile_Walls_050"] = (6, 648, 720),
            ["Tile_Walls_051"] = (24, 2592, 2880),
            ["Tile_Walls_052"] = (24, 2592, 2880),
            ["Tile_Walls_053"] = (24, 2592, 2880),
            ["Tile_Walls_054"] = (24, 2592, 2880),
            ["Tile_Walls_055"] = (11, 1188, 1320),
            ["Tile_Walls_056"] = (14, 1512, 1680),
            ["Tile_Walls_057"] = (17, 1836, 2040),
            ["Tile_Walls_058"] = (24, 2592, 2880),
            ["Tile_Walls_059"] = (24, 2592, 2880),
            ["Tile_Walls_060"] = (24, 2592, 3904),
            ["Tile_Walls_061"] = (16, 1728, 1920),
            ["Tile_Walls_062"] = (22, 2376, 2640),
            ["Tile_Walls_063"] = (17, 1836, 2040),
            ["Tile_Walls_064"] = (24, 2592, 2880),
            ["Tile_Walls_065"] = (24, 2592, 2880),
            ["Tile_Walls_066"] = (24, 2592, 2880),
            ["Tile_Walls_067"] = (16, 1728, 2368),
            ["Tile_Walls_068"] = (22, 2376, 2640),
            ["Tile_Walls_071"] = (4, 432, 864),
            ["Tile_Walls_073"] = (6, 648, 1296),
            ["Tile_Walls_075"] = (6, 648, 1296),
            ["Tile_Walls_076"] = (2, 216, 432),
            ["Tile_Walls_077"] = (7, 756, 1512),
            ["Tile_Walls_078"] = (3, 324, 648),
            ["Tile_Walls_079"] = (2, 216, 432),
            ["Tile_Walls_080"] = (6, 648, 1296),
            ["Tile_Walls_081"] = (2, 216, 432),
            ["Tile_Walls_084"] = (4, 432, 864),
            ["Tile_Walls_086"] = (6, 648, 1296),
            ["Tile_Walls_088"] = (6, 648, 1296),
            ["Tile_Walls_089"] = (2, 216, 432),
            ["Tile_Walls_090"] = (7, 756, 1512),
            ["Tile_Walls_091"] = (3, 324, 648),
            ["Tile_Walls_092"] = (2, 216, 432),
            ["Tile_Walls_093"] = (6, 648, 1296),
            ["Tile_Walls_094"] = (2, 216, 432),
            ["Window_Rail.048"] = (1, 108, 216),
            ["Window_Rail.051"] = (1, 108, 216),
            ["Window_Rail.060"] = (1, 108, 216),
            ["Window_Rail.069"] = (1, 108, 216),
        },
        [Art + "Factory_V29_WarehouseProps.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Dispatch_Sign_Post.002"] = (1, 108, 216),
            ["Dock_Shutter.002"] = (1, 108, 216),
            ["Dock_Shutter.003"] = (1, 108, 216),
            ["Inspection_Bench_Top.002"] = (1, 108, 216),
            ["Inspection_Bench_Top.003"] = (1, 108, 216),
            ["Inspection_Terminal_Display.002"] = (1, 108, 120),
            ["Inspection_Terminal_Display.003"] = (1, 108, 120),
            ["Inspection_Terminal_Handle.002"] = (1, 108, 216),
            ["Inspection_Terminal_Handle.003"] = (1, 108, 216),
            ["Maintenance_Cabinet.003"] = (1, 108, 216),
            ["Maintenance_Cabinet_Display.002"] = (1, 108, 120),
            ["Maintenance_Cabinet_Display.003"] = (1, 108, 120),
            ["Maintenance_Cabinet_Door.003"] = (1, 108, 216),
            ["Maintenance_Cabinet_Handle.002"] = (1, 108, 216),
            ["Maintenance_Cabinet_Handle.003"] = (1, 108, 216),
            ["Tile_WarehouseProps_002"] = (4, 432, 864),
            ["Tile_WarehouseProps_004"] = (2, 216, 432),
            ["Tile_WarehouseProps_005"] = (2, 216, 432),
            ["Tile_WarehouseProps_006"] = (3, 324, 648),
            ["Tile_WarehouseProps_007"] = (6, 648, 1296),
            ["Tile_WarehouseProps_008"] = (2, 216, 432),
            ["Tile_WarehouseProps_009"] = (4, 432, 864),
            ["Tile_WarehouseProps_011"] = (21, 2268, 4536),
            ["Tile_WarehouseProps_014"] = (21, 2268, 4536),
            ["Tile_WarehouseProps_017"] = (3, 324, 648),
            ["Tile_WarehouseProps_020"] = (3, 324, 648),
            ["Tile_WarehouseProps_022"] = (18, 1944, 3888),
            ["Tile_WarehouseProps_023"] = (4, 432, 864),
            ["Tile_WarehouseProps_024"] = (4, 432, 864),
            ["Tile_WarehouseProps_025"] = (6, 648, 1296),
            ["Tile_WarehouseProps_026"] = (18, 1944, 3888),
            ["Tile_WarehouseProps_027"] = (4, 432, 864),
            ["Tile_WarehouseProps_028"] = (4, 432, 864),
            ["Tile_WarehouseProps_029"] = (6, 648, 1296),
            ["Tile_WarehouseProps_030"] = (12, 1296, 2592),
            ["Tile_WarehouseProps_031"] = (7, 756, 1512),
            ["Tile_WarehouseProps_032"] = (4, 432, 864),
            ["Tile_WarehouseProps_033"] = (4, 432, 864),
            ["Tile_WarehouseProps_034"] = (8, 864, 1728),
            ["Tile_WarehouseProps_035"] = (2, 216, 432),
            ["Tile_WarehouseProps_036"] = (28, 3024, 6048),
            ["Tile_WarehouseProps_037"] = (5, 540, 1080),
            ["Tile_WarehouseProps_040"] = (16, 1728, 3456),
            ["Tile_WarehouseProps_041"] = (2, 216, 432),
            ["Tile_WarehouseProps_043"] = (2, 216, 432),
            ["Tile_WarehouseProps_050"] = (5, 540, 1080),
            ["Tile_WarehouseProps_052"] = (2, 216, 432),
            ["Tile_WarehouseProps_053"] = (14, 1512, 3024),
            ["Tile_WarehouseProps_054"] = (6, 648, 1296),
            ["Tile_WarehouseProps_058"] = (5, 540, 1080),
            ["Tile_WarehouseProps_060"] = (2, 216, 432),
            ["Tile_WarehouseProps_061"] = (14, 1512, 3024),
            ["Tile_WarehouseProps_062"] = (6, 648, 1296),
            ["Tile_WarehouseProps_066"] = (6, 648, 1296),
            ["Tile_WarehouseProps_067"] = (2, 216, 432),
            ["Tile_WarehouseProps_068"] = (2, 216, 432),
            ["Tile_WarehouseProps_069"] = (6, 648, 1296),
            ["Tile_WarehouseProps_070"] = (6, 648, 1296),
            ["Tile_WarehouseProps_072"] = (9, 972, 1944),
            ["Tile_WarehouseProps_073"] = (2, 216, 432),
            ["Tile_WarehouseProps_074"] = (2, 216, 432),
            ["Tile_WarehouseProps_075"] = (8, 864, 1728),
            ["Tile_WarehouseProps_076"] = (8, 864, 1728),
            ["Tile_WarehouseProps_078"] = (3, 324, 648),
            ["Tile_WarehouseProps_079"] = (2, 216, 432),
            ["Tile_WarehouseProps_080"] = (2, 216, 432),
            ["Tile_WarehouseProps_081"] = (4, 432, 864),
            ["Tile_WarehouseProps_082"] = (4, 432, 864),
            ["Tile_WarehouseProps_084"] = (2, 216, 432),
            ["Tile_WarehouseProps_087"] = (16, 1728, 3456),
            ["Tile_WarehouseProps_088"] = (2, 216, 432),
            ["Tile_WarehouseProps_090"] = (15, 1620, 3240),
            ["Tile_WarehouseProps_093"] = (2, 216, 432),
            ["Tile_WarehouseProps_095"] = (15, 1620, 3240),
            ["Tile_WarehouseProps_098"] = (30, 3240, 3600),
            ["Tile_WarehouseProps_099"] = (28, 3024, 3360),
            ["Tile_WarehouseProps_100"] = (4, 432, 480),
            ["Tile_WarehouseProps_101"] = (4, 432, 480),
            ["Tile_WarehouseProps_102"] = (7, 756, 1511),
            ["Tile_WarehouseProps_104"] = (5, 540, 1080),
            ["Tile_WarehouseProps_106"] = (2, 216, 432),
            ["Tile_WarehouseProps_107"] = (2, 216, 240),
            ["Tile_WarehouseProps_108"] = (2, 216, 432),
            ["Tile_WarehouseProps_109"] = (12, 1296, 2592),
            ["Tile_WarehouseProps_111"] = (4, 432, 864),
            ["Tile_WarehouseProps_112"] = (4, 432, 480),
            ["Tile_WarehouseProps_113"] = (24, 2592, 5184),
            ["Tile_WarehouseProps_115"] = (8, 864, 1728),
            ["Tile_WarehouseProps_116"] = (8, 864, 960),
            ["Tile_WarehouseProps_117"] = (7, 756, 1512),
            ["Tile_WarehouseProps_119"] = (5, 540, 1080),
            ["Tile_WarehouseProps_121"] = (2, 216, 432),
            ["Tile_WarehouseProps_122"] = (2, 216, 240),
            ["Tile_WarehouseProps_123"] = (2, 216, 432),
            ["Tile_WarehouseProps_124"] = (2, 216, 240),
            ["Tile_WarehouseProps_125"] = (8, 864, 1728),
            ["Tile_WarehouseProps_127"] = (4, 432, 864),
            ["Tile_WarehouseProps_129"] = (4, 432, 864),
            ["Tile_WarehouseProps_130"] = (4, 432, 480),
            ["Tile_WarehouseProps_131"] = (3, 324, 648),
            ["Tile_WarehouseProps_133"] = (2, 216, 432),
            ["Tile_WarehouseProps_134"] = (3, 324, 648),
            ["Tile_WarehouseProps_135"] = (2, 216, 432),
            ["Tile_WarehouseProps_136"] = (7, 756, 1512),
            ["Tile_WarehouseProps_137"] = (20, 2160, 2400),
            ["Tile_WarehouseProps_138"] = (7, 756, 616),
            ["Tile_WarehouseProps_139"] = (7, 756, 1512),
            ["Tile_WarehouseProps_140"] = (20, 2160, 2400),
            ["Tile_WarehouseProps_141"] = (7, 756, 616),
            ["Tile_WarehouseProps_142"] = (4, 432, 480),
            ["Tile_WarehouseProps_145"] = (4, 432, 480),
            ["Top_Crate_Label.027"] = (1, 108, 88),
            ["Top_Crate_Label.031"] = (1, 108, 88),
            ["V05_Ordered_Stand.026"] = (1, 108, 216),
            ["V05_Ordered_Stand.027"] = (1, 108, 216),
            ["V05_Ordered_Stand.029"] = (1, 108, 216),
            ["Warehouse_Top_Tier_Crate.027"] = (1, 108, 216),
            ["Warehouse_Top_Tier_Crate.031"] = (1, 108, 216),
        },
        [Art + "WarehouseRackLabels_Draft.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Rack02_Labels"] = (16, 1728, 0),
            ["Rack04_Labels"] = (12, 1296, 0),
        },
        [Art + "WarehouseWindows_FourPane_Draft.fbx"] = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["Remaining_018"] = (2, 216, 32),
            ["Window_01_Frame"] = (5, 540, 56),
            ["Window_01_Glass"] = (1, 12, 24),
            ["Window_02_Frame"] = (6, 648, 56),
            ["Window_02_Glass"] = (1, 12, 24),
        },
    };
}
