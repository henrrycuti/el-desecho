using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
public sealed class TripoJournalist : MonoBehaviour {
    public const string Folder="Characters/TripoJournalist/";
    Mesh filtered, torchSurface; public Transform GripPoint { get; private set; }
    Material material; Texture2D skinDetail;
    SkinnedMeshRenderer skin;
    GameObject art;
    readonly Dictionary<string,Transform> joints=new();
    Transform Bone(string name)=>joints.TryGetValue(name,out var v)?v:null;
    public static TripoJournalist Mount(Transform parent,string side,int style) {
        if(!parent) return null;
        var model=Resources.Load<GameObject>(Folder+"Journalist");
        var atlas=Resources.Load<Texture2D>(Folder+"BaseColor");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!model || !atlas || !shader) return null;
        var root=new GameObject(side==null?"Protagonista Tripo":"Protagonista Tripo / "+side);
        root.transform.SetParent(parent,false);
        var p=root.AddComponent<TripoJournalist>();
        p.art=Instantiate(model,root.transform,false);
        p.skin=p.art.GetComponentInChildren<SkinnedMeshRenderer>(true);
        foreach(var node in p.art.GetComponentsInChildren<Transform>(true)) {
            var n=node.name; int idx=n.LastIndexOf(':');
            if(idx>=0) n=n.Substring(idx+1);
            else if(n.StartsWith("mixamorig",StringComparison.Ordinal)) n=n.Substring(9).TrimStart('_');
            p.joints[n]=node;
        }
        foreach(var a in p.art.GetComponentsInChildren<Animator>(true)) a.enabled=false;
        if(!p.skin || !p.skin.sharedMesh || (side!=null && !p.KeepArm(side))) {
            root.SetActive(false); Clean(root); return null;
        }
        p.material=new Material(shader){name="Protagonista Tripo / textura original"};
        p.material.SetTexture("_BaseMap",atlas);
        p.material.SetFloat("_Smoothness",.28f);
        var normal=Resources.Load<Texture2D>(Folder+"Normal");
        if(normal){p.material.SetTexture("_BumpMap",normal);p.material.SetFloat("_BumpScale",1.20f);p.material.EnableKeyword("_NORMALMAP");}
        p.skin.sharedMaterial=p.material;
        p.skin.updateWhenOffscreen=true;
        if(side!=null) {
            p.skin.renderingLayerMask=1u<<7; p.skin.shadowCastingMode=ShadowCastingMode.Off;
            p.skin.receiveShadows=false;p.skin.lightProbeUsage=LightProbeUsage.Off;
            p.material.SetTexture("_EmissionMap",atlas);
            p.material.SetColor("_EmissionColor",new Color(.15f,.14f,.13f));p.material.EnableKeyword("_EMISSION");
            p.skinDetail=MakeSkinDetail();
            p.material.SetTexture("_DetailNormalMap",p.skinDetail);
            p.material.SetFloat("_DetailNormalMapScale",.56f);
            p.material.SetTextureScale("_DetailAlbedoMap",new Vector2(9,9));
            p.material.EnableKeyword("_DETAIL_MULX2");
            var elbow=p.Bone(side+"ForeArm"); var wrist=p.Bone(side+"Hand");
            if(!elbow || !wrist || !p.Bone(side+"Arm") || !p.Bone(side+"HandIndex1") ||
               !p.Bone(side+"HandMiddle1") || !p.Bone(side+"HandPinky1")){
                root.SetActive(false);Clean(root);return null;
            }
            // Scale the authored hands and forearm together, independent of FBX units.
            float length=Vector3.Distance(elbow.position,wrist.position);
            if(length<.00001f){root.SetActive(false);Clean(root);return null;}
            p.art.transform.localScale*=.205f/length;
            if(style==0) { p.PoseTorch(); p.torchSurface=TorchGripSurface.BakeAndFit(p.skin,parent); }
            else if(style==1) p.Grip(side,new Vector3(-.049f,-.043f,.006f),Vector3.up,new Vector3(.74f,.02f,.67f),new Vector3(-.29f,-.23f,-.22f),.85f);
            else if(style==3) p.Grip(side,new Vector3(-.044f,-.047f,.011f),Vector3.up,new Vector3(.77f,.05f,.64f),
                new Vector3(-.23f,-.24f,-.21f),.83f);
            else p.PoseGesture(1);
        } else {
            var bounds=p.MeshBounds();
            if(bounds.size.y<.001f){root.SetActive(false);Clean(root);return null;}
            p.art.transform.localScale*=1.75f/bounds.size.y;
            p.Fall();
        }
        return p;
    }

    bool KeepArm(string side) {
        var m=skin.sharedMesh;
        if(!m.isReadable) return false;
        var w=m.boneWeights;
        if(w.Length!=m.vertexCount) return false;
        var bs=skin.bones;
        bool[] valid=new bool[bs.Length];
        var upper=Bone(side+"Arm");
        if(!upper) return false;
        for(int i=0;i<bs.Length;i++) valid[i]=bs[i] && (bs[i]==upper || bs[i].IsChildOf(upper));
        float Weight(int n,float f)=>n>=0 && n<valid.Length && valid[n]?f:0;
        bool[] keep=new bool[w.Length];
        for(int i=0;i<w.Length;i++) {
            var v=w[i];
            keep[i]=Weight(v.boneIndex0,v.weight0)+Weight(v.boneIndex1,v.weight1)+Weight(v.boneIndex2,v.weight2)+Weight(v.boneIndex3,v.weight3)>.64f;
        }
        var faces=new List<int>();
        var ids=new Dictionary<int,int>();
        var prev=m.vertices;var normals=m.normals;var uv=m.uv;var tangents=m.tangents;
        var verts=new List<Vector3>();var ns=new List<Vector3>();var uvs=new List<Vector2>();var ts=new List<Vector4>();var weights=new List<BoneWeight>();
        int Add(int i){if(ids.TryGetValue(i,out int k))return k; k=verts.Count;ids[i]=k;verts.Add(prev[i]);weights.Add(w[i]);
            if(normals.Length==prev.Length)ns.Add(normals[i]);if(uv.Length==prev.Length)uvs.Add(uv[i]);if(tangents.Length==prev.Length)ts.Add(tangents[i]);return k;}
        for(int sub=0;sub<m.subMeshCount;sub++){
            var tris=m.GetTriangles(sub);
            for(int i=0;i<tris.Length;i+=3)if(keep[tris[i]]&&keep[tris[i+1]]&&keep[tris[i+2]]){
                faces.Add(Add(tris[i]));faces.Add(Add(tris[i+1]));faces.Add(Add(tris[i+2]));
            }
        }
        if(faces.Count<300)return false;
        filtered=new Mesh{name="Tripo / "+side+" brazo FP"};
        filtered.SetVertices(verts);if(ns.Count>0)filtered.SetNormals(ns);if(uvs.Count>0)filtered.SetUVs(0,uvs);
        if(ts.Count>0)filtered.SetTangents(ts);filtered.bindposes=m.bindposes;filtered.boneWeights=weights.ToArray();
        filtered.SetTriangles(faces,0,true);if(ns.Count==0)filtered.RecalculateNormals();
        skin.sharedMesh=filtered;skin.localBounds=filtered.bounds;return true;
    }

    void PoseTorch() {
        var axis=new Vector3(-.255f,.19f,.948f).normalized;
        Grip("Right",new Vector3(.085f,-.080f,.245f)+axis*.004f,axis,new Vector3(.60f,.77f,.08f),
            new Vector3(.32f,-.32f,-.18f),1.0f,true);
    }

    public void PoseGesture(int kind) {
        // The left hand remains separate from the torch and uses its own wrist/palm.
        if(kind==1 || kind==6) {
            // Relaxed reach for lockers and doors, rather than a wide hand flare.
            Grip("Left",new Vector3(-.17f,-.081f,.24f),new Vector3(.83f,.54f,.04f),
                new Vector3(.05f,-.10f,1f),new Vector3(-.33f,-.25f,-.14f),kind==6?.39f:.29f);
            return;
        }
        float curl=kind==4 || kind==7 ? .7f : kind==3 || kind==5 ? .86f : kind==6 || kind==8 ? .54f : .14f;
        Vector3 center=kind==2?new Vector3(-.124f,-.10f,.21f):new Vector3(-.15f,-.026f,.24f);
        Vector3 target=kind==4?Vector3.forward:new Vector3(.33f,.48f,.75f);
        Grip("Left",center,target,new Vector3(.8f,.4f,.1f),new Vector3(-.32f,-.26f,-.14f),curl);
    }

    readonly Dictionary<Transform,Quaternion> bind=new();
    void Grip(string side, Vector3 center,Vector3 axis,Vector3 inward,Vector3 shoulder,float curl,bool wrapsTorch=false) {
        foreach(var kv in bind)kv.Key.localRotation=kv.Value;
        var upper=Bone(side+"Arm");var fore=Bone(side+"ForeArm");var wrist=Bone(side+"Hand");
        var middle=Bone(side+"HandMiddle1");var index=Bone(side+"HandIndex1");var little=Bone(side+"HandPinky1");
        Vector3 across=(index.position-little.position).normalized;
        Vector3 forward=Vector3.ProjectOnPlane(middle.position-wrist.position,across).normalized;
        Vector3 normal=Vector3.Cross(across,forward).normalized*(side=="Right"?1f:-1f);
        foreach(var digit in new[]{"Index","Middle","Ring","Pinky","Thumb"}) {
            var first=Bone(side+"Hand"+digit+"1");var second=Bone(side+"Hand"+digit+"2");
            var flex=first && second?Vector3.Cross((second.position-first.position).normalized,normal).normalized:Vector3.zero;
            if(wrapsTorch && first && digit!="Thumb") {
                if(!bind.ContainsKey(first))bind.Add(first,first.localRotation);
                float spread=digit=="Index"?3.6f:digit=="Pinky"?-3.6f:digit=="Ring"?-1f:1f;
                var spreadQ=Quaternion.AngleAxis(spread,normal);
                first.rotation=spreadQ*first.rotation;flex=spreadQ*flex;
            }
            for(int bone=1;bone<=3;bone++) {
                var a=Bone(side+"Hand"+digit+bone);var next=Bone(side+"Hand"+digit+(bone+1));
                if(!a||!next)continue;
                if(!bind.ContainsKey(a))bind.Add(a,a.localRotation);
                var direction=(next.position-a.position).normalized;
                var turnAxis=Vector3.Cross(direction,normal).normalized;
                if(digit=="Thumb")turnAxis=Vector3.Cross(direction,middle.position-a.position).normalized;
                else if(wrapsTorch)turnAxis=flex;
                if(turnAxis.sqrMagnitude>.01f) {
                    float amount=digit=="Thumb"?(bone==1?33:bone==2?25:19):(bone==1?57:bone==2?61:33);
                    if(wrapsTorch) amount=digit=="Thumb"?(bone==1?42:bone==2?31:22):bone==1?
                                                (digit=="Index"?72:digit=="Middle"?81:digit=="Ring"?75:56):
                        bone==2?(digit=="Index"?97:digit=="Middle"?100:digit=="Ring"?101:103):
                        (digit=="Index"?76:digit=="Pinky"?75:82);
                    a.rotation=Quaternion.AngleAxis(amount*curl,turnAxis)*a.rotation;
                }
            }
        }

        var centerInPalm=Vector3.Lerp(wrist.position,middle.position,1.10f)+normal*(wrapsTorch?.022f:.018f*curl);
        var targetUp=Vector3.ProjectOnPlane(inward,axis);
        if(targetUp.sqrMagnitude<.001f)targetUp=Vector3.ProjectOnPlane(Vector3.up,axis);
        var goalRotation=transform.rotation*Quaternion.LookRotation(axis,targetUp)
            *Quaternion.Inverse(Quaternion.LookRotation(across,forward));
        var desired=transform.TransformPoint(center)+goalRotation*(wrist.position-centerInPalm);
        var desiredRotation=goalRotation*wrist.rotation;
        float aLen=Vector3.Distance(upper.position,fore.position),bLen=Vector3.Distance(fore.position,wrist.position);
        var directionToBase=(transform.TransformPoint(shoulder)-desired).normalized;
        float restDistance=Mathf.Clamp(Vector3.Distance(transform.TransformPoint(shoulder),desired),Mathf.Abs(aLen-bLen)+.001f,aLen+bLen-.005f);
        upper.position=desired+directionToBase*restDistance;
        var travel=(desired-upper.position).normalized;
        float projection=(aLen*aLen-bLen*bLen+restDistance*restDistance)/(2*restDistance);
        float rise=Mathf.Sqrt(Mathf.Max(0,aLen*aLen-projection*projection));
        var pole=Vector3.ProjectOnPlane(transform.TransformDirection(new Vector3(side=="Right"?.63f:-.63f,-1f,0)),travel).normalized;
        var elbow=upper.position+travel*projection+pole*rise;
        upper.rotation=Quaternion.FromToRotation(fore.position-upper.position,elbow-upper.position)*upper.rotation;
        fore.rotation=Quaternion.FromToRotation(wrist.position-fore.position,desired-fore.position)*fore.rotation;
        wrist.rotation=desiredRotation;
        if(!GripPoint){GripPoint=new GameObject("Centro del agarre").transform;GripPoint.SetParent(wrist,false);}
        var jointScale=wrist.lossyScale;
        GripPoint.localScale=new Vector3(1f/Mathf.Max(.0001f,Mathf.Abs(jointScale.x)),1f/Mathf.Max(.0001f,Mathf.Abs(jointScale.y)),1f/Mathf.Max(.0001f,Mathf.Abs(jointScale.z)));
        GripPoint.SetPositionAndRotation(transform.TransformPoint(center),transform.rotation*Quaternion.LookRotation(axis,targetUp));
    }

    public Bounds MeshBounds() {
        var baked=new Mesh();skin.BakeMesh(baked);
        var b=new Bounds(skin.transform.position,Vector3.zero);
        var v=baked.vertices;
        if(v.Length>0){b=new Bounds(skin.transform.TransformPoint(v[0]),Vector3.zero);
            foreach(var point in v) b.Encapsulate(skin.transform.TransformPoint(point));}
        Clean(baked);return b;
    }

    void Fall() {
        void Aim(string start,string end,Vector3 towards) {
            var a=Bone(start);var b=Bone(end);
            if(a && b) a.rotation=Quaternion.FromToRotation(b.position-a.position,transform.TransformDirection(towards))*a.rotation;
        }
        Aim("RightArm","RightForeArm",new Vector3(.76f,-.64f,.01f));
        Aim("LeftArm","LeftForeArm",new Vector3(-.54f,-.84f,.06f));
        Aim("RightForeArm","RightHand",new Vector3(.79f,-.48f,.31f));
        Aim("LeftForeArm","LeftHand",new Vector3(.41f,-.84f,.34f));
        Aim("RightUpLeg","RightLeg",new Vector3(.13f,-1,.09f));
        Aim("LeftUpLeg","LeftLeg",new Vector3(-.12f,-1,-.02f));
        art.transform.localRotation=Quaternion.Euler(-88,0,8);
    }

    static Texture2D MakeSkinDetail(){
        const int size=64;
        var normal=new Texture2D(size,size,TextureFormat.RGBA32,true,true){
            name="Microrelieve FP",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4
        };
        var height=new float[size*size];var pixels=new Color32[height.Length];var rng=new System.Random(5525);
        for(int i=0;i<height.Length;i++)height[i]=(float)rng.NextDouble();
        float H(int x,int y)=>height[((y+size)%size)*size+(x+size)%size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            var n=new Vector3((H(x-1,y)-H(x+1,y))*.56f,(H(x,y-1)-H(x,y+1))*.56f,1).normalized;
            pixels[y*size+x]=(Color32)new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
        }
        normal.SetPixels32(pixels);normal.Apply(true,true);return normal;
    }
    void OnDestroy(){Clean(material);Clean(filtered);Clean(skinDetail);Clean(torchSurface);}
    static void Clean(UnityEngine.Object o){if(!o)return;if(Application.isPlaying)Destroy(o);else DestroyImmediate(o);}
}
}
