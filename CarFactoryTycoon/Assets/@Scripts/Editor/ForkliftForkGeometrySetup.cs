#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Computes conservative collision metadata from the actual immutable fork mesh.
internal static class ForkliftForkGeometrySetup
{
    sealed class Data { internal MeshFilter target; internal Mesh mesh; internal Bounds carriage, leftBlade, rightBlade; internal int triangles; }
    [MenuItem("Tools/CarFactory/Apply Verified Fork Geometry")]
    static void Apply()
    {
        var art=UnityEngine.Object.FindFirstObjectByType<FactoryInteriorArt>();if(!art){Debug.LogError("Factory art missing");return;}
        var models=new List<Transform>();foreach(var t in art.GetComponentsInChildren<Transform>(true))
            if(t.name.StartsWith("Receiving_Forklift_parked.") || t.name.StartsWith("Forklift_drive."))models.Add(t);
        if(models.Count!=2){Debug.LogError("Expected two original forklift models: "+models.Count);return;}
        var plans=new List<Data>();
        foreach(var model in models){var data=Measure(model);if(data==null)return;plans.Add(data);}
        foreach(var data in plans)
        {
            var geometry=data.target.GetComponent<ForkliftForkGeometry>();
            if(!geometry)geometry=Undo.AddComponent<ForkliftForkGeometry>(data.target.gameObject);
            Undo.RecordObject(geometry,"Apply verified forklift fork bounds");
            geometry.verifiedMesh=data.mesh;geometry.verifiedVertexCount=data.mesh.vertexCount;
            geometry.verifiedTriangleCount=data.triangles;geometry.uncoveredTriangleCount=0;geometry.coverageVerified=true;
            geometry.parts=new[]{new ForkliftForkGeometry.Part{localBounds=data.carriage,bladeOnly=false},new ForkliftForkGeometry.Part{localBounds=data.leftBlade,bladeOnly=true},new ForkliftForkGeometry.Part{localBounds=data.rightBlade,bladeOnly=true}};
            PrefabUtility.RecordPrefabInstancePropertyModifications(geometry);EditorUtility.SetDirty(geometry);
        }
        EditorSceneManager.MarkSceneDirty(art.gameObject.scene);
        Debug.Log("Verified fork geometry applied to both forklift instances; scene not saved.");
    }
    static Data Measure(Transform source)
    {
        var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("ForkGeometryPreview");SceneManager.MoveGameObjectToScene(root,scene);
        try
        {
            var model=UnityEngine.Object.Instantiate(source,root.transform);model.SetPositionAndRotation(source.position,source.rotation);
            var rigType=Type.GetType("FactoryLiftRig, Assembly-CSharp");if(rigType==null){Debug.LogError("FactoryLiftRig missing");return null;}
            var rig=Activator.CreateInstance(rigType,new object[]{root.transform,model,null});
            var body=(Transform)rigType.GetProperty("Body").GetValue(rig);var fork=(Transform)rigType.GetProperty("Fork").GetValue(rig);
            MeshFilter measured=null,original=null;
            foreach(var f in fork.GetComponentsInChildren<MeshFilter>(true))if(f.name=="tripo_part_5" && f.GetComponent<Renderer>() && f.GetComponent<Renderer>().enabled){measured=f;break;}
            foreach(var f in source.GetComponentsInChildren<MeshFilter>(true))if(f.name=="tripo_part_5" && f.GetComponent<Renderer>() && f.GetComponent<Renderer>().enabled){original=f;break;}
            if(!measured || !original || measured.sharedMesh!=original.sharedMesh){Debug.LogError("Fork mesh mismatch: "+source.name);return null;}
            var mesh=measured.sharedMesh;var v=mesh.vertices;var tris=mesh.triangles;
            if(v.Length!=1766 || tris.Length!=1099*3){Debug.LogError("Fork source geometry changed; refusing metadata");return null;}
            var matrix=body.worldToLocalMatrix*measured.transform.localToWorldMatrix;
            var bounds=new Bounds[3];var has=new bool[3];var groupForTriangle=new int[tris.Length/3];var counts=new int[3];
            for(int j=0;j<tris.Length;j+=3)
            {
                var a=matrix.MultiplyPoint3x4(v[tris[j]]);var b=matrix.MultiplyPoint3x4(v[tris[j+1]]);var c=matrix.MultiplyPoint3x4(v[tris[j+2]]);
                bool low=a.z>=.6f&&b.z>=.6f&&c.z>=.6f&&a.y<=.12f&&b.y<=.12f&&c.y<=.12f;
                int g=low&&a.x<-.16f&&b.x<-.16f&&c.x<-.16f?1:low&&a.x>.16f&&b.x>.16f&&c.x>.16f?2:0;
                groupForTriangle[j/3]=g;counts[g]++;
                for(int k=0;k<3;k++){var point=v[tris[j+k]];if(!has[g]){bounds[g]=new Bounds(point,Vector3.zero);has[g]=true;}else bounds[g].Encapsulate(point);}
            }
            if(!has[0] || !has[1] || !has[2]){Debug.LogError("Fork partition empty");return null;}
            bounds[0].Expand(.00002f);bounds[1].Expand(.00002f);bounds[2].Expand(.00002f);
            int uncovered=0;
            for(int j=0;j<tris.Length;j+=3){var b=bounds[groupForTriangle[j/3]];if(!b.Contains(v[tris[j]])||!b.Contains(v[tris[j+1]])||!b.Contains(v[tris[j+2]]))uncovered++;}
            if(uncovered!=0){Debug.LogError("Fork partition uncovered triangles: "+uncovered);return null;}
            Debug.Log(source.name+": fork triangles="+(tris.Length/3)+", carriage="+counts[0]+", left="+counts[1]+", right="+counts[2]+", uncovered=0");
            return new Data{target=original,mesh=mesh,carriage=bounds[0],leftBlade=bounds[1],rightBlade=bounds[2],triangles=tris.Length/3};
        }
        finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
}
#endif
