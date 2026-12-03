using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed partial class LabEquipmentSet : MonoBehaviour {
    public const string RootName="Estaciones de trabajo LAB03";
    const string Path="Lab03/Equipos/";
    static readonly string[] Crt={"CRT_Monitor","CRT_Pantalla","CRT_Teclado","CRT_Mouse","CRT_Caja","CRT_Frente","CRT_Cable"};
    static readonly string[] Rack={"Rack_Base","Rack_Tubos"};
    readonly Dictionary<string,Material> materials=new();
    readonly Dictionary<string,Mesh> assets=new();
    Material signal, glass, greenLiquid;
    Mesh volumes;
    Shader shader;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded-=Loaded; SceneManager.sceneLoaded+=Loaded; }
    static void Loaded(Scene scene,LoadSceneMode mode) { if(scene.name=="C1_Laboratorio") Install(scene); }
    public static LabEquipmentSet Install(Scene scene) {
        if(scene.name!="C1_Laboratorio" || !scene.isLoaded) return null;
        var lab=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="C1_Laboratorio");
        if(!lab) return null;
        var old=lab.transform.Find(RootName);
        if(old) return old.GetComponent<LabEquipmentSet>();
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) return null;
        var tables=lab.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Mesa de laboratorio")
            .OrderBy(t=>t.position.z).ThenBy(t=>t.position.x).ToArray();
        var office=lab.transform.Find("Oficina de seguridad/Escritorio") ??
            lab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Escritorio");
        var rig=new GameObject(RootName).transform;
        rig.SetParent(lab.transform,false);
        var kit=rig.gameObject.AddComponent<LabEquipmentSet>();
        kit.shader=shader; kit.Build(tables,office); kit.BuildWreckage(lab.transform);
        return kit;
    }
    void Build(Transform[] tables,Transform office) {
        signal=Surface("Pantalla de guardia",new Color(.055f,.105f,.085f),.48f,.11f);
        signal.EnableKeyword("_EMISSION");
        signal.SetColor("_EmissionColor",new Color(.028f,.084f,.051f));
        glass=Surface("Vidrio de laboratorio empanado",new Color(.33f,.52f,.49f,.78f),.81f,.12f);
        glass.SetFloat("_Surface",1); glass.SetFloat("_ZWrite",0);
        glass.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
        glass.SetOverrideTag("RenderType","Transparent"); glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.renderQueue=(int)RenderQueue.Transparent;
        for(int i=0;i<tables.Length;i++) {
            var table=tables[i]; var top=table.Find("Tablero");
            if(!top || !top.TryGetComponent<Renderer>(out var r)) continue;
            var mount=new GameObject("Fila "+(i+1)).transform;
            mount.SetParent(transform,false);
            var c=r.bounds.center;
            mount.SetPositionAndRotation(new Vector3(c.x,r.bounds.max.y+.008f,c.z),table.rotation);
            Model(mount,"Computadora CRT A",new Vector3(-.65f,0,.018f),0,Crt,i==0);
            Model(mount,"Computadora CRT B",new Vector3(.65f,0,.018f),0,Crt,i==1);
            var holder=Model(mount,"Gradilla con tubos",new Vector3(0,0,i==0?-.265f:.22f),i==1?-8:0,Rack);
            AddLiquid(holder);
            if(i==0) Model(mount,"Microscopio compuesto",new Vector3(0,0,.14f),0,new[]{"Microscopio_Cuerpo"});
            if(i==1) {
                Model(mount,"Vaso de precipitados",new Vector3(-.115f,0,-.15f),0,new[]{"Vaso_Vidrio"});
                Model(mount,"Matraz",new Vector3(.10f,0,-.24f),-11,new[]{"Matraz_Vidrio"});
                Model(mount,"Probeta",new Vector3(.16f,0,-.04f),0,new[]{"Probeta_Vidrio"});
            }
        }
        if(office && office.TryGetComponent<Renderer>(out var desk)) {
            var r=desk.bounds;
            var p=new GameObject("Puesto de seguridad").transform;
            p.SetParent(transform,false);
            p.SetPositionAndRotation(new Vector3(r.center.x,r.max.y+.008f,r.center.z),office.rotation);
            Model(p,"Computadora CRT de seguridad",new Vector3(-.24f,0,.02f),0,Crt,true);
        }
    }

    Transform Model(Transform parent,string title,Vector3 place,float angle,string[] keys,bool powered=false) {
        var anchor=new GameObject(title).transform;
        anchor.SetParent(parent,false);
        anchor.SetLocalPositionAndRotation(place,Quaternion.Euler(0,angle,0));
        foreach(var key in keys) {
            if(!assets.TryGetValue(key,out var mesh)) assets[key]=mesh=Resources.Load<Mesh>(Path+key);
            if(!mesh) continue;
            var leaf=new GameObject(key);
            leaf.transform.SetParent(anchor,false);
            leaf.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=leaf.AddComponent<MeshRenderer>();
            draw.sharedMaterial=powered && key=="CRT_Pantalla"?signal:GetSurface(key);
            draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        return anchor;
    }

    void AddLiquid(Transform holder) {
        if(!greenLiquid) {
            greenLiquid=Surface("Muestra verde de LAB03",new Color(.075f,.48f,.18f),.74f,.06f);
            greenLiquid.EnableKeyword("_EMISSION");
            greenLiquid.SetColor("_EmissionColor",new Color(.022f,.12f,.036f));
            var b=new StreetCinematic.Batch();
            var heights=new[]{.144f,.173f,.157f,.191f,.150f};
            for(int i=0;i<5;i++) {
                float x=(i-2)*.0587f;
                float h=heights[i];
                b.Pipe(new[]{ new Vector3(x,.057f,0),new Vector3(x,.071f,0),
                             new Vector3(x,h-.001f,0),new Vector3(x,h,0) },
                       new[]{.011f,.0145f,.0145f,.0136f},12);
            }
            volumes=b.Make(); volumes.name="Volumen verde y menisco de cada tubo";
        }
        var go=new GameObject("Líquido verde en cinco tubos");
        go.transform.SetParent(holder,false);
        go.AddComponent<MeshFilter>().sharedMesh=volumes;
        var renderer=go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=greenLiquid;renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    }

    static void TransparentShell(Material mat) {
        mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);
        mat.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
        mat.SetOverrideTag("RenderType","Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue=(int)RenderQueue.Transparent;
    }

    Material GetSurface(string key) {
        if(key.EndsWith("_Vidrio")) return glass;
        if(materials.TryGetValue(key,out var mat)) return mat;
        var color=new Color(.71f,.73f,.67f);
        string texture=key, normal=null;
        if(key=="CRT_Pantalla") { color=new Color(.043f,.063f,.060f); texture=null; }
        if(key=="CRT_Cable") { color=new Color(.095f,.10f,.086f); texture=null; }
        if(key.StartsWith("Rack_")) { color=Color.white; texture="RackColor"; normal="RackNormal"; }
        if(key.StartsWith("Microscopio")) { color=new Color(.88f,.88f,.83f); texture="MicroscopioColor"; normal="MicroscopioNormal"; }
        mat=Surface(key,color,key=="CRT_Pantalla" ? .57f:.28f,key=="CRT_Pantalla" ? .20f:.035f);
        if(texture!=null && Resources.Load<Texture2D>(Path+texture) is Texture2D colorMap)
            mat.SetTexture("_BaseMap",colorMap);
        if(normal!=null && Resources.Load<Texture2D>(Path+normal) is Texture2D normalMap) {
            mat.SetTexture("_BumpMap",normalMap); mat.EnableKeyword("_NORMALMAP");
        }
        if(key=="Rack_Tubos") {
            mat.SetColor("_BaseColor",new Color(.56f,.71f,.65f,.24f));
            mat.SetFloat("_Smoothness",.72f);
            TransparentShell(mat);
        }
        materials.Add(key,mat);
        return mat;
    }
    Material Surface(string title,Color color,float smooth,float metal) {
        var m=new Material(shader){name=title,enableInstancing=true};
        m.SetColor("_BaseColor",color); m.SetFloat("_Metallic",metal); m.SetFloat("_Smoothness",smooth);
        return m;
    }
    void OnDestroy() {
        ReleaseWreckage();
        foreach(var m in materials.Values) Release(m);
        Release(signal); Release(glass); Release(greenLiquid);
        if(volumes) { if(Application.isPlaying) Destroy(volumes); else DestroyImmediate(volumes); }
    }
    static void Release(Material m) { if(!m) return; if(Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
}
}
