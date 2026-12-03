using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Visual storytelling only; each figure stays along a wall and never receives collision.
[DisallowMultipleComponent]
public sealed class SewerMaskedScientists : MonoBehaviour {
    public const string RootName = "Cientificos blancos caidos en alcantarillas";
    static readonly Vector3 North = Vector3.forward, East = Vector3.right, South = Vector3.back, West = Vector3.left;
    static readonly (int x,int y,Vector3 wall)[] Crossroads = {
        (11,7,North),(13,2,North),(15,2,North),(17,4,East),(13,5,East),(4,7,North)
    };
    static readonly (int x,int y,Vector3 wall)[] Investigation = {
        (16,1,East),(7,3,West),(4,1,North),(10,2,East),(14,5,North),(10,7,North),(8,9,South)
    };
    static readonly (int x,int y,Vector3 wall)[] Exit = {
        (4,5,North),(2,5,North),(11,5,North),(3,7,South),(16,5,North)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded-=Loaded;
        SceneManager.sceneLoaded+=Loaded;
    }
    static void Loaded(Scene scene,LoadSceneMode mode) { Install(scene); }

    public static SewerMaskedScientists Install(Scene scene) {
        if(!scene.isLoaded) return null;
        var candidates=scene.name switch {
            "C2_TresCaminos"=>Crossroads,
            "C3_Investigacion"=>Investigation,
            "C4_PuertaSalida"=>Exit,
            _=>null
        };
        if(candidates==null) return null;
        var tunnels=scene.GetRootGameObjects().Select(o=>o.transform.Find("Alcantarilla")).FirstOrDefault(t=>t);
        if(!tunnels) return null;
        var old=tunnels.Find(RootName);
        if(old) return old.GetComponent<SewerMaskedScientists>();
        if(scene.name=="C3_Investigacion") {
            SewerPierCollision.Install(scene);
            SewerContainerHides.Install(scene);
        }
        var root=new GameObject(RootName);
        root.transform.SetParent(tunnels,false);
        var group=root.AddComponent<SewerMaskedScientists>();
        bool dryExit=scene.name=="C4_PuertaSalida";
        group.Place(tunnels,candidates,dryExit?1:2,dryExit);
        return group;
    }

    void Place(Transform tunnels,(int x,int y,Vector3 wall)[] candidates,int maximum,bool dryExit) {
        int count=0;
        Physics.SyncTransforms();
        var reserved=tunnels.parent.GetComponentsInChildren<Interactable>()
            .Select(x=>x.transform.position).ToArray();
        foreach(var candidate in candidates) {
            var cell=tunnels.Find("Celda "+candidate.x+","+candidate.y);
            var floor=cell ? cell.Find("Suelo") : null;
            if(!floor || !floor.TryGetComponent<Collider>(out var ground)) continue;
            // A long axis parallel to the side wall. Keep at least a metre free toward the cell centre.
            var tangent=Vector3.Cross(Vector3.up,candidate.wall);
            foreach(float off in new[]{.15f,-.65f,.64f}) {
                var position=cell.position+candidate.wall*1.74f+tangent*off;
                position.y=ground.bounds.max.y;
                var water=cell.Find("Agua")?.GetComponent<Renderer>();
                float wet=water && water.enabled ? water.bounds.max.y-position.y : 0f;
                var rotation=Quaternion.LookRotation(count%2==0?tangent:-tangent);
                if(reserved.Any(x=>Vector3.ProjectOnPlane(x-position,Vector3.up).sqrMagnitude<3.24f))
                    continue;
                float lift=wet>.045f ? wet+.011f : 0f;
                if(dryExit) {
                    // C4's drawn surfaces are separate from the collision floor.
                    // A narrow service plinth above their highest layer prevents the cuffs crossing it.
                    lift=Mathf.Max(lift,.17f);
                    foreach(var layer in new[]{"Suelo seco","Polvo"}) {
                        var cover=cell.Find(layer)?.GetComponent<Renderer>();
                        if(cover && cover.enabled) lift=Mathf.Max(lift,cover.bounds.max.y-position.y+.08f);
                    }
                }
                if(Physics.CheckBox(position+Vector3.up*(.40f+lift),new Vector3(.43f,.32f,.94f),rotation,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                var visualFloor=position+Vector3.up*lift;
                var body=WhiteMaskedScientist.Place(transform,visualFloor,rotation.eulerAngles.y,count%2!=0);
                if(!body) continue;
                body.name="Cientifico blanco caido "+(count+1);
                if(lift>.045f) AddLowShelf(body,position,visualFloor.y,rotation,ground,dryExit);
                count++;
                break;
            }
            if(count>=maximum) break;
        }
    }

    static void AddLowShelf(Transform body,Vector3 position,float top,Quaternion rotation,Collider ground,bool dryExit) {
        float height=top-position.y;
        var pad=GameObject.CreatePrimitive(PrimitiveType.Cube);
        pad.name="Borde de mantenimiento";
        pad.transform.SetPositionAndRotation(position+Vector3.up*(height*.5f),rotation);
        pad.transform.localScale=new Vector3(dryExit ? .92f : .82f,height,dryExit ? 1.92f : 1.83f);
        pad.transform.SetParent(body,true);
        var c=pad.GetComponent<Collider>();
        c.enabled=false;
        if(Application.isPlaying) Destroy(c); else DestroyImmediate(c);
        var material=ground.GetComponent<Renderer>();
        if(material) pad.GetComponent<MeshRenderer>().sharedMaterial=material.sharedMaterial;
    }
}
}
