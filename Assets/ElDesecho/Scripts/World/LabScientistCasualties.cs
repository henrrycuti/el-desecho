
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class LabScientistCasualties : MonoBehaviour {
    public const string RootName="Victimas del laboratorio LAB03";
    const string ResourcesPath="Lab/ScientistCasualties/";
    static readonly string[] PoseNames={"ScientistSupino","ScientistCostado","ScientistBocaAbajo"};
    readonly List<Object> owned=new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded-=OnScene; SceneManager.sceneLoaded+=OnScene; }
    static void OnScene(Scene scene,LoadSceneMode mode) { if(scene.name=="C1_Laboratorio") Install(scene); }
    public static LabScientistCasualties Install(Scene scene) {
        if(!scene.isLoaded || scene.name!="C1_Laboratorio") return null;
        var level=scene.GetRootGameObjects().FirstOrDefault(go=>go.name=="C1_Laboratorio");
        if(!level) return null;
        var prior=level.transform.Find(RootName);
        if(prior) return prior.GetComponent<LabScientistCasualties>();
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        var map=Resources.Load<Texture2D>(ResourcesPath+"Scientist_Albedo");
        if(!shader || !map) return null;
        var models=PoseNames.Select(key=>Resources.Load<GameObject>(ResourcesPath+key)).ToArray();
        if(models.Any(model=>!model)) return null;
        var anchors=level.GetComponentsInChildren<Transform>(true)
            .Where(t=>t.name=="Cuerpo de cientifico" && t.Find("Bata") && t.Find("Cabeza"))
            .OrderBy(t=>t.position.x).ToArray();
        if(anchors.Length==0) return null;

        var root=new GameObject(RootName);
        root.transform.SetParent(level.transform,false);
        var dressing=root.AddComponent<LabScientistCasualties>();
        dressing.Build(level.transform,anchors,models,shader,map);
        return dressing;
    }

    void Build(Transform level,Transform[] anchors,GameObject[] models,Shader shader,Texture2D map) {
        var cloth=new[]{
            Suit(shader,map,new Color(.72f,.74f,.69f),"Bioseguridad / polvo de laboratorio"),
            Suit(shader,map,new Color(.62f,.66f,.62f),"Bioseguridad / tela humeda"),
            Suit(shader,map,new Color(.70f,.66f,.67f),"Bioseguridad / tela manchada")
        };
        var stains=new StreetCinematic.Batch();
        for(int i=0;i<anchors.Length;i++) {
            var anchor=anchors[i];
            int variant=i%models.Length;
            var group=new GameObject("Cientifico caido "+(i+1)+" / "+PoseNames[variant]).transform;
            group.SetParent(transform,false);
            group.SetPositionAndRotation(anchor.position,anchor.rotation*Quaternion.Euler(0f,180f+(i==1 ? -10f : i==2 ? 13f : 0f),0f));
            var model=Instantiate(models[variant],group,false).transform;
            var meshes=model.GetComponentsInChildren<MeshRenderer>();
            if(meshes.Length==0) continue;
            bool first=true;
            var b=new Bounds();
            foreach(var renderer in meshes) {
                var r=renderer.localBounds;
                var matrix=group.worldToLocalMatrix*renderer.localToWorldMatrix;
                for(int j=0;j<8;j++) {
                    var point=matrix.MultiplyPoint3x4(new Vector3((j&1)==0?r.min.x:r.max.x,(j&2)==0?r.min.y:r.max.y,(j&4)==0?r.min.z:r.max.z));
                    if(first) { b=new Bounds(point,Vector3.zero); first=false; } else b.Encapsulate(point);
                }
                renderer.sharedMaterial=cloth[variant];
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            float scale=(i==1 ? 1.58f : 1.70f)/Mathf.Max(.01f,b.size.z);
            group.localScale=Vector3.one*scale;
            model.localPosition+=new Vector3(-b.center.x, .012f-b.min.y,-b.center.z);
            foreach(var name in new[]{"Bata","Cabeza","Mancha"}) {
                var saved=anchor.Find(name);
                if(saved && saved.TryGetComponent<Renderer>(out var renderer)) renderer.enabled=false;
            }

            var at=transform.InverseTransformPoint(anchor.position);
            at.y+=.014f;
            var right=transform.InverseTransformDirection(anchor.right);
            var along=transform.InverseTransformDirection(anchor.forward);
            stains.Decal(at+along*.17f-right*.16f,right*.58f,along*.75f,i%2==0);
            stains.Decal(at-along*.55f+right*.33f,right*.27f,along*.40f,i%2!=0);
            stains.Decal(at+along*.84f+right*.29f,right*.13f,along*.24f,i%2==0);
        }
        // Residue is scattered at the edges of other working rooms, not on readable clues.
        var rooms=level.Find("Laboratorio");
        if(rooms) {
            foreach(var entry in new[]{
                ("Sala 1,4",new Vector3(.85f,.013f,-.71f),.42f,.58f),
                ("Sala 6,6",new Vector3(-.89f,.013f,1.10f),.43f,.34f),
                ("Sala 8,8",new Vector3(.87f,.013f,-.84f),.59f,.38f),
                ("Sala 13,9",new Vector3(.75f,.013f,.54f),.47f,.31f),
                ("Sala 15,7",new Vector3(-.50f,.013f,1.04f),.29f,.47f)
            }) {
                var room=rooms.Find(entry.Item1);
                if(!room) continue;
                var at=transform.InverseTransformPoint(room.TransformPoint(entry.Item2));
                stains.Decal(at,Vector3.right*entry.Item3,Vector3.back*entry.Item4,true);
                stains.Decal(at+new Vector3(.45f,0,-.58f),Vector3.right*entry.Item3*.48f,Vector3.back*entry.Item4*.56f,false);
            }
        }
        DrawStains(stains);
    }

    Material Suit(Shader shader,Texture2D map,Color tint,string title) {
        var m=Hold(new Material(shader){name=title});
        m.SetTexture("_BaseMap",map);
        m.SetColor("_BaseColor",tint);
        m.SetFloat("_Smoothness",.29f);
        return m;
    }

    void DrawStains(StreetCinematic.Batch stains) {
        var shader=Resources.Load<Shader>("Street/Weathering");
        if(!shader) return;
        var m=Hold(new Material(shader){name="Residuo violeta no luminoso"});
        m.SetTexture("_BaseMap",Hold(MakeStainMask()));
        m.SetColor("_Tint",new Color(.32f,.10f,.36f,.70f));
        var go=new GameObject("Manchas violetas / restos de contaminacion");
        go.transform.SetParent(transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=Hold(stains.Make());
        go.AddComponent<MeshRenderer>().sharedMaterial=m;
    }

    static Texture2D MakeStainMask() {
        const int n=96;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false) {name="Borde quebrado / manchas LAB03",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float angle=Mathf.Atan2(v,u);
            float radius=Mathf.Sqrt(u*u*1.39f+v*v*.88f);
            float edge=.58f + .10f*Mathf.Sin(angle*7f+.4f)+ .05f*Mathf.Sin(angle*13f-1.2f)+.025f*Mathf.Sin(angle*21f);
            float blend=Mathf.Clamp01((edge-radius)*13f);
            for(int k=0;k<11;k++) {
                float a=k*2.39996f,d=.46f+.045f*(k%8);
                float px=u-Mathf.Cos(a)*d,pz=v-Mathf.Sin(a)*d;
                float droplet=.019f+.010f*(k%5);
                blend=Mathf.Max(blend,Mathf.Clamp01((droplet-Mathf.Sqrt(px*px+pz*pz))*44f)*.63f);
            }
            var opacity=blend*(.70f+.11f*Mathf.Sin(u*37.2f)*Mathf.Sin(v*49.8f));
            pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(opacity*255f));
        }
        tex.SetPixels32(pixels); tex.Apply(false,true);
        return tex;
    }

    T Hold<T>(T asset) where T:Object { owned.Add(asset); return asset; }
    void OnDestroy() {
        foreach(var asset in owned) if(asset) {
            if(Application.isPlaying) Destroy(asset); else DestroyImmediate(asset);
        }
    }
}
}
