using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Reuse the authored escape corridor, table and crouch-only duct, while skipping the old map quest.
public sealed class EarlySewerApproach : MonoBehaviour {
    CreatureBrain hunter;
    Transform release;
    bool released;
    readonly List<Material> materials=new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded-=Install;
        SceneManager.sceneLoaded+=Install;
    }

    static void Install(Scene scene,LoadSceneMode mode) {
        var director=ChapterManager.Instance;
        if(mode!=LoadSceneMode.Single || scene.name!=RouteCampaign.ApproachScene ||
            !director || ChapterManager.TestMode || director.Chapter!=RouteCampaign.First ||
            director.SelectedRoute!=StoryRoute.Unselected || !RouteCampaign.EarlyRoutesAvailable)return;
        var roots=scene.GetRootGameObjects();
        var story=roots.SelectMany(g=>g.GetComponentsInChildren<ObjectiveManager>(true)).FirstOrDefault();
        var original=roots.SelectMany(g=>g.GetComponentsInChildren<Chapter2Events>(true)).FirstOrDefault();
        var actions=roots.SelectMany(g=>g.GetComponentsInChildren<Interactable>(true)).ToArray();
        var oldSyringe=actions.FirstOrDefault(a=>a.eventId=="adrenalina");
        var ductStep=story ? story.steps.FirstOrDefault(s=>s.completeOn=="conducto") : null;
        var supplySpawn=roots.SelectMany(g=>g.GetComponentsInChildren<SpawnPoint>(true))
            .FirstOrDefault(s=>s.id==RouteCampaign.ApproachSpawn);
        if(!story || ductStep==null || !supplySpawn || !original || !original.creature || !oldSyringe)return;

        var helper=new GameObject("Escape de laboratorio hacia el cruce").AddComponent<EarlySewerApproach>();
        SceneManager.MoveGameObjectToScene(helper.gameObject,scene);
        helper.hunter=original.creature;
        helper.hunter.startDormant=true;
        helper.release=supplySpawn.transform;
        original.enabled=false;
        foreach(var a in actions) {
            if(a.eventId=="plano")a.enabled=false;
            else if(a.eventId=="adrenalina")a.gameObject.SetActive(false);
        }
        helper.PlaceSupplies(oldSyringe);
        story.steps=new List<ObjectiveStep>{new ObjectiveStep {
            objective="Recoge suministros si los necesitas y cruza el conducto",
            completeOn="conducto",
            lines=new[]{"Algo sigue detrás de mí. Hay una abertura al final del pasadizo."},
            marker=ductStep.marker,
            gpsRoute=ductStep.marker ? new[]{ductStep.marker} : new Transform[0],
            checkpoint=true,
            checkpointSpawn=RouteCampaign.ApproachSpawn,
            loadScene=RouteCampaign.ForkScene,
            loadSpawn="llegada"
        }};
        Debug.Log("EARLY_SEWER_APPROACH_READY: authored corridor, medical pickup and duct");
    }

    void OnEnable()=>StoryEvents.Raised+=React;
    void OnDisable()=>StoryEvents.Raised-=React;
    void OnDestroy(){foreach(var mat in materials) if(mat)Destroy(mat);}

    void React(string id) {
        if(!hunter)return;
        if(id=="conducto-entrada" && !released && FirstPersonController.Current && release) {
            released=true;
            hunter.chaseSpeed=3.5f;
            hunter.Ambush(release.position,FirstPersonController.Current.transform.position);
            ObjectiveManager.Instance?.Say("Viene detrás de mí. Tengo que agacharme y cruzar por la abertura.");
        } else if(id=="conducto") {
            hunter.SetDormant(true);
        }
    }

    void PlaceSupplies(Interactable oldSyringe) {
        var table=oldSyringe.transform.parent ? oldSyringe.transform.parent.Find("Mesa") : null;
        var renderer=table ? table.GetComponent<Renderer>() : null;
        var center=renderer ? renderer.bounds.center : oldSyringe.transform.position;
        float top=renderer ? renderer.bounds.max.y : oldSyringe.transform.position.y-.045f;
        var surface=new Vector3(center.x,top,center.z);
        var gl=new GameObject("Luz blanca de suministros").AddComponent<Light>();
        gl.transform.SetParent(transform,false);
        gl.transform.position=surface+Vector3.up*1.15f;
        gl.type=LightType.Point;gl.color=new Color(.79f,.86f,1f);gl.intensity=1.75f;gl.range=3f;
        gl.shadows=LightShadows.None;
        if(!Equipment.Adrenaline) {
            var a=Pickup("Recoger adrenalina","adrenalina",surface+new Vector3(-.26f,.045f,0));
            if(!AdrenalineSyringe.TryAttach(a))Shape(a,PrimitiveType.Cylinder,"Dosis ámbar",Vector3.zero,new Vector3(.09f,.14f,.09f),new Color(.95f,.59f,.12f));
        }
        if(!Equipment.Antidote) {
            var b=Pickup("Recoger antídoto","antidoto",surface+new Vector3(.26f,.17f,0));
            if(!AntidoteBottle.TryAttach(b,top))Shape(b,PrimitiveType.Cylinder,"Frasco azul",Vector3.zero,new Vector3(.11f,.16f,.11f),new Color(.22f,.62f,1f));
        }
    }

    Transform Pickup(string prompt,string tool,Vector3 position) {
        var g=new GameObject(prompt);
        g.transform.SetParent(transform,false);
        g.transform.position=position;
        var hit=g.AddComponent<BoxCollider>();
        hit.isTrigger=true;
        hit.size=new Vector3(.40f,.34f,.47f);
        var use=g.AddComponent<Interactable>();
        use.prompt=prompt;use.eventId="transicion-"+tool;use.give=tool;
        use.onlyWhenObjective=false;use.singleUse=true;use.hideOnUse=true;
        return g.transform;
    }

    void Shape(Transform root,PrimitiveType type,string label,Vector3 at,Vector3 scale,Color color) {
        var art=GameObject.CreatePrimitive(type);art.name=label;
        art.transform.SetParent(root,false);art.transform.localPosition=at;art.transform.localScale=scale;
        var collider=art.GetComponent<Collider>();
        collider.enabled=false;Destroy(collider);
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader)return;
        var mat=new Material(shader){name=label};
        mat.SetColor("_BaseColor",color);
        mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*.33f);
        art.GetComponent<Renderer>().sharedMaterial=mat;materials.Add(mat);
    }
}
}
