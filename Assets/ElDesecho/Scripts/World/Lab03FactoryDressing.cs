using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class Lab03FactoryDressing : MonoBehaviour {
    public const string RootName = "LAB03 · piezas de fábrica";
    const string Resource = "Sewer/OldFactory/";
    readonly List<Material> owned = new();

    internal static void Install(Scene scene) {
        if (scene.name != "P1_Alcantarilla" || !scene.isLoaded) return;
        var door=scene.GetRootGameObjects()
            .SelectMany(x=>x.GetComponentsInChildren<Interactable>(true))
            .FirstOrDefault(x=>x.eventId=="puerta-laboratorio");
        if (!door) return;
        // The décor is a sibling of the existing interaction, not part of the moving door.
        var parent=door.transform.parent;
        if (!parent || parent.Find(RootName)) return;
        var distributor=Resources.Load<GameObject>(Resource+"Distribuidor");
        var duct=Resources.Load<GameObject>(Resource+"Ducto");
        var panel=Resources.Load<GameObject>(Resource+"Panel");
        var oxide=Resources.Load<Texture2D>(Resource+"Oxido");
        var metal=Resources.Load<Texture2D>(Resource+"Metal");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if (!distributor || !duct || !panel || !oxide || !metal || !shader) return;
        var root=new GameObject(RootName);
        root.transform.SetParent(parent,false);
        root.transform.SetPositionAndRotation(door.transform.position, door.transform.rotation);
        var kit=root.AddComponent<Lab03FactoryDressing>();
        var rusty=kit.Surface(shader,oxide,"Hierro con óxido · Old Factory",new Color(.64f,.64f,.55f),.14f,.35f);
        var oldSteel=kit.Surface(shader,metal,"Acero húmedo · Old Factory",new Color(.63f,.67f,.61f),.17f,.44f);
        // Leave the central 2.5 m unobstructed. Place the bulky pieces out by the side walls.
        kit.Place(distributor,"Distribuidor lateral",new Vector3(-2.19f,.15f,.89f),-14f,
            new Vector3(.70f,.73f,.72f),rusty);
        kit.Place(duct,"Ducto vertical",new Vector3(2.34f,.13f,2.13f),-12f,
            new Vector3(.83f,.67f,.81f),oldSteel);
        kit.Place(panel,"Panel de mantenimiento",new Vector3(2.31f,.35f,.66f),-18f,
            new Vector3(.29f,.73f,1f),rusty);
        var glow=new GameObject("Rebote ámbar de mantenimiento");
        glow.transform.SetParent(root.transform,false);
        glow.transform.localPosition=new Vector3(-1.32f,2.65f,1.57f);
        var l=glow.AddComponent<Light>();
        l.type=LightType.Point; l.color=new Color(.90f,.69f,.37f);
        l.intensity=.55f; l.range=3.1f; l.shadows=LightShadows.None;
    }

    Material Surface(Shader shader,Texture2D texture,string title,Color tint,float metallic,float smoothness) {
        var m=new Material(shader) {name=title,enableInstancing=true};
        m.SetTexture("_BaseMap",texture); m.SetColor("_BaseColor",tint);
        m.SetFloat("_Metallic",metallic); m.SetFloat("_Smoothness",smoothness);
        owned.Add(m);
        return m;
    }

    void Place(GameObject asset,string label,Vector3 position,float yaw,Vector3 scale,Material material) {
        var mount=new GameObject(label).transform;
        mount.SetParent(transform,false);
        mount.localPosition=position;
        mount.localRotation=Quaternion.Euler(0,yaw,0);
        mount.localScale=scale;
        var prop=Instantiate(asset,mount,false);
        foreach(var r in prop.GetComponentsInChildren<MeshRenderer>(true)) {
            var faces=r.sharedMaterials;
            for(int i=0;i<faces.Length;i++) faces[i]=material;
            r.sharedMaterials=faces;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
    }

    void OnDestroy() {
        foreach(var m in owned)
            if(m) { if(Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
    }
}
}
