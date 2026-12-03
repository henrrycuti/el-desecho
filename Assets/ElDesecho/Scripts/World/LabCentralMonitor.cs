using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public sealed class LabCentralMonitor : MonoBehaviour {
    public const string Name="Pantalla central de monitoreo";
    readonly List<Object> resources = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded-=Loaded; SceneManager.sceneLoaded+=Loaded; }
    static void Loaded(Scene scene, LoadSceneMode mode) => Install(scene);

    public static LabCentralMonitor Install(Scene scene) {
        if(scene.name!="C1_Laboratorio" || !scene.isLoaded) return null;
        var room=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="C1_Laboratorio");
        if(!room) return null;
        var existing=room.transform.Find(Name);
        if(existing) return existing.GetComponent<LabCentralMonitor>();
        var texture=Resources.Load<Texture2D>("Lab03/PantallaCentral");
        var lit=Shader.Find("Universal Render Pipeline/Lit");
        var unlit=Shader.Find("Universal Render Pipeline/Unlit");
        if(!texture || !lit || !unlit) return null;
        var root=new GameObject(Name);
        root.transform.SetParent(room.transform,false);
        root.transform.localPosition=new Vector3(28f,4.48f,-22.43f);
        var monitor=root.AddComponent<LabCentralMonitor>();
        monitor.Make(lit,unlit,texture);
        foreach(var label in room.GetComponentsInChildren<TextMesh>(true)) {
            if(!label.name.StartsWith("Letrero LABORATORIO 03",System.StringComparison.Ordinal)) continue;
            if(label.TryGetComponent<Renderer>(out var rendered)) rendered.enabled=false;
        }
        return monitor;
    }

    void Make(Shader lit, Shader unlit, Texture2D texture) {
        var casing=Material(lit,"Marco metálico negro",new Color(.106f,.127f,.111f));
        casing.SetFloat("_Metallic",.28f); casing.SetFloat("_Smoothness",.33f);
        var hardware=Material(lit,"Herrajes satinados",new Color(.23f,.257f,.231f));
        hardware.SetFloat("_Metallic",.4f); hardware.SetFloat("_Smoothness",.37f);
        var active=Material(unlit,"Cristal de monitor fijo",new Color(.86f,.92f,.89f));
        active.SetTexture("_BaseMap",texture);
        var steel=new StreetCinematic.Batch();
        steel.Box(new Vector3(0,0,.042f),new Vector3(3.84f,1.70f,.20f));
        steel.Box(new Vector3(0,0,-.071f),new Vector3(3.70f,1.554f,.043f));
        Draw("Chasis y bisel de acero",steel.Make(),casing);
        var mount=new StreetCinematic.Batch();
        foreach(float x in new[]{-1.24f,1.24f}) {
            mount.Box(new Vector3(x,0,.24f),new Vector3(.105f,1.92f,.24f));
            mount.Box(new Vector3(x,.90f,.245f),new Vector3(.258f,.077f,.125f));
            mount.Box(new Vector3(x,-.90f,.245f),new Vector3(.258f,.077f,.125f));
        }
        for(int i=0;i<6;i++) mount.Box(new Vector3(1.40f+i*.065f,-.793f,-.065f),new Vector3(.031f,.017f,.016f));
        Draw("Anclajes de pared y tornillería",mount.Make(),hardware);
        var sheet=new Mesh{name="Superficie de pantalla"};
        sheet.vertices=new[] {
            new Vector3(-1.784f,-.744f,-.100f),new Vector3(1.784f,-.744f,-.100f),
            new Vector3(-1.784f,.744f,-.100f),new Vector3(1.784f,.744f,-.100f)};
        sheet.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
        sheet.triangles=new[]{0,2,1,1,2,3};
        sheet.RecalculateNormals();sheet.RecalculateBounds();
        Draw("Panel de telemetría",sheet,active);
    }

    Material Material(Shader shader,string title,Color color) {
        var result=new Material(shader){name=title};
        result.SetColor("_BaseColor",color);
        resources.Add(result);
        return result;
    }
    void Draw(string n,Mesh mesh,Material material) {
        resources.Add(mesh);
        var part=new GameObject(n);
        part.transform.SetParent(transform,false);
        part.AddComponent<MeshFilter>().sharedMesh=mesh;
        var render=part.AddComponent<MeshRenderer>();
        render.sharedMaterial=material;
        render.shadowCastingMode=ShadowCastingMode.Off;
        render.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    }
    void OnDestroy() {
        foreach(var item in resources)
            if(item) { if(Application.isPlaying) Destroy(item); else DestroyImmediate(item); }
    }
}
}
