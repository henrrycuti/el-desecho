using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
// The torch never changes grip in the right hand. Resolve that held pose once;
// the arm and flashlight still move together with the normal viewmodel motion.
internal static class TorchGripSurface {
    static readonly Vector3 Origin=new(.085f,-.080f,.245f);
    static readonly Vector3 Axis=new Vector3(-.255f,.19f,.948f).normalized;
    static readonly float[] ProfileT={0,.03f,.13f,.16f,.64f,.72f,.81f,.93f,.96f,1};
    static readonly float[] ProfileR={.013f,.017f,.017f,.014f,.014f,.021f,.024f,.024f,.026f,.026f};

    internal static float BodyRadius(Vector3 point,out Vector3 fromAxis) {
        Vector3 d=point-Origin;
        float s=Vector3.Dot(d,Axis);
        fromAxis=d-Axis*s;
        if(s<-.067f||s>.111f)return 0;
        if(s>=.093f)return .026f;
        float t=Mathf.Clamp01((s+.067f)/.174f);
        float radius=.013f;
        for(int i=1;i<ProfileT.Length;i++)if(t<=ProfileT[i]){radius=Mathf.Lerp(ProfileR[i-1],ProfileR[i],Mathf.InverseLerp(ProfileT[i-1],ProfileT[i],t));break;}
        if(t>=.15f && t<=.66f)radius=Mathf.Max(radius,.0163f);
        return radius;
    }

    internal static Mesh BakeAndFit(SkinnedMeshRenderer skin,Transform torch) {
        if(!skin||!torch)return null;
        var source=skin.sharedMesh;
        if(!source || source.vertexCount<300 || source.subMeshCount!=1)return null;
        var mesh=new Mesh{name="Mano derecha suavizada / linterna"};
        var ps=source.vertices;var ns=source.normals;
        var weights=source.boneWeights;var bones=skin.bones;var bind=source.bindposes;
        var skinning=new Matrix4x4[bones.Length];
        for(int i=0;i<bones.Length;i++) skinning[i]=bones[i]?skin.transform.worldToLocalMatrix*bones[i].localToWorldMatrix*bind[i]:Matrix4x4.identity;
        var verts=new List<Vector3>(ps.Length);
        var normals=new List<Vector3>(ps.Length);
        var uv=new List<Vector2>(source.uv);
        for(int i=0;i<ps.Length;i++){
            var w=weights[i];var p=ps[i];var n=ns[i];
            Vector3 Pose(int ix,float q,bool normal) => q<=0 ? Vector3.zero : q*(normal?skinning[ix].MultiplyVector(n):skinning[ix].MultiplyPoint3x4(p));
            verts.Add(Pose(w.boneIndex0,w.weight0,false)+Pose(w.boneIndex1,w.weight1,false)+Pose(w.boneIndex2,w.weight2,false)+Pose(w.boneIndex3,w.weight3,false));
            normals.Add((Pose(w.boneIndex0,w.weight0,true)+Pose(w.boneIndex1,w.weight1,true)+Pose(w.boneIndex2,w.weight2,true)+Pose(w.boneIndex3,w.weight3,true)).normalized);
        }
        int[] original=source.GetTriangles(0);
        var indices=new List<int>(original.Length*4);
        var midpoints=new Dictionary<long,int>(original.Length);
        Vector3 Shape(Vector3 p){
            Vector3 q=torch.InverseTransformPoint(skin.transform.TransformPoint(p));
            float limit=BodyRadius(q,out var radial);
            if(limit<=0)return p;
            // Small clearance also accounts for the chord between two vertex samples.
            float safe=limit+.0020f;
            float r=radial.magnitude;
            if(r<safe)q+=(r>1e-5f?radial/r:Vector3.right)*(safe-r);
            return skin.transform.InverseTransformPoint(torch.TransformPoint(q));
        }
        int AddMid(int a,int b){
            int low=Mathf.Min(a,b),high=Mathf.Max(a,b);
            long key=((long)low<<32)|(uint)high;
            if(midpoints.TryGetValue(key,out int known))return known;
            var start=verts[a];var end=verts[b];var d=end-start;
            Vector3 n0=normals[a],n1=normals[b];
            var half=(start+end)*.5f;
            if(Vector3.Dot(n0,n1)>.30f) {
                // A curved midpoint rounds knuckles and fingertips while retaining source UVs.
                var nudge=(Vector3.Dot(d,n1)*n1-Vector3.Dot(d,n0)*n0)*.25f;
                half+=Vector3.ClampMagnitude(nudge,d.magnitude*.18f);
            }
            int index=verts.Count;midpoints[key]=index;verts.Add(half);
            normals.Add((n0+n1).normalized);uv.Add((uv[a]+uv[b])*.5f);return index;
        }
        for(int j=0;j<original.Length;j+=3){
            int a=original[j],b=original[j+1],c=original[j+2];
            int ab=AddMid(a,b),bc=AddMid(b,c),ca=AddMid(c,a);
            indices.Add(a);indices.Add(ab);indices.Add(ca);
            indices.Add(ab);indices.Add(b);indices.Add(bc);
            indices.Add(ca);indices.Add(bc);indices.Add(c);
            indices.Add(ab);indices.Add(bc);indices.Add(ca);
        }
        for(int i=0;i<verts.Count;i++)verts[i]=Shape(verts[i]);
        mesh.Clear();
        mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
        mesh.SetTriangles(indices,0,true);mesh.RecalculateTangents();
        var holder=new GameObject("Superficie continua de la mano derecha");
        holder.transform.SetParent(skin.transform,false);
        holder.AddComponent<MeshFilter>().sharedMesh=mesh;
        var visible=holder.AddComponent<MeshRenderer>();
        visible.sharedMaterial=skin.sharedMaterial;
        visible.shadowCastingMode=ShadowCastingMode.Off;
        visible.receiveShadows=false;visible.renderingLayerMask=skin.renderingLayerMask;
        visible.lightProbeUsage=LightProbeUsage.Off;
        skin.enabled=false;
        return mesh;
    }
}
}
