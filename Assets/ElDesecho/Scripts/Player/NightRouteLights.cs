using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class NightRouteLights : MonoBehaviour {
    const int MaxMarks=6;
    readonly RaycastHit[] checks=new RaycastHit[16];
    readonly List<Vector3> vertices=new(MaxMarks*12);
    readonly List<int> indices=new(MaxMarks*12);
    GameObject layer; XRayTarget clue;
    Mesh mesh;
    Material material;
    float nextUpdate;
    int shown;
    public int VisibleCount => layer && layer.activeSelf ? shown : 0;

    public void Trace(FirstPersonController player,ObjectiveManager objective,bool enabled,bool immediate=false) {
        if(!enabled||!player||!objective||objective.InDialogue) {
            if(layer)layer.SetActive(false); if(clue)clue.gameObject.SetActive(false);
            nextUpdate=0;return;
        }
        if(!immediate&&Time.unscaledTime<nextUpdate)return;
        nextUpdate=Time.unscaledTime+.24f;
        var current=objective.Current;
        TraceClue(player,current);
        Vector3 start=player.transform.position;
        bool route=objective.TryGetGpsGuide(start,out var goal,out _);
        if(!route && current?.marker)goal=current.marker.position;
        else if(!route) {
            if(layer)layer.SetActive(false); if(clue)clue.gameObject.SetActive(false); return;
        }
        var delta=goal-start;delta.y=0;
        float length=delta.magnitude;
        if(length<.55f){if(layer)layer.SetActive(false);return;}
        var forward=delta/length;var right=Vector3.Cross(Vector3.up,forward);
        float limit=Mathf.Min(11f,length-.18f);
        // Stop on the first solid obstacle even if a fallback marker is beyond it.
        var scene=player.gameObject.scene.GetPhysicsScene();
        int total=scene.Raycast(start+Vector3.up*.42f,forward,checks,limit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        for(int i=0;i<total;i++){
            var hit=checks[i];var collider=hit.collider;
            if(!collider||collider.GetComponentInParent<FirstPersonController>()||collider.GetComponentInParent<CreatureBrain>())continue;
            limit=Mathf.Min(limit,hit.distance-.30f);
        }
        vertices.Clear();indices.Clear();shown=0;
        float spacing=Mathf.Clamp((limit-.65f)/5f,.78f,1.75f);
        for(float d=.80f;d<=limit&&shown<MaxMarks;d+=spacing) {
            Vector3 point=start+forward*d;
            if(!scene.Raycast(point+Vector3.up*.8f,Vector3.down,out var ground,2.1f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||ground.normal.y<.63f)continue;
            point.y=ground.point.y+.166f;
            // Use one connected chevron, entirely above the local water surface.
            var left=point-right*.185f-forward*.12f;
            var tip=point+forward*.17f;
            var end=point+right*.185f-forward*.12f;
            point.y=Mathf.Max(Mathf.Max(AboveWater(left),AboveWater(tip)),
                Mathf.Max(AboveWater(end),AboveWater(point)));
            Chevron(point,forward,right);
            shown++;
        }
        if(shown==0){if(layer)layer.SetActive(false);return;}
        if(!layer){
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)return;
            layer=new GameObject("Rastro de luces solo con vision nocturna");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(layer,player.gameObject.scene);
            mesh=new Mesh{name="Huellas de guia del visor"};
            mesh.MarkDynamic();
            layer.AddComponent<MeshFilter>().sharedMesh=mesh;
            var render=layer.AddComponent<MeshRenderer>();
            material=new Material(shader);
            material.SetColor("_BaseColor",new Color(.07f,.32f,.15f));
            material.SetColor("_EmissionColor",new Color(.13f,.40f,.21f) * 1.10f);
            material.EnableKeyword("_EMISSION");material.SetFloat("_Smoothness",.025f);
            render.sharedMaterial=material;render.shadowCastingMode=ShadowCastingMode.Off;render.receiveShadows=false;
        }
        mesh.Clear();mesh.SetVertices(vertices);mesh.SetTriangles(indices,0,true);mesh.RecalculateNormals();
        layer.SetActive(true);
    }
    public static Transform ClueFor(string sceneName,ObjectiveStep step) {
        if(string.IsNullOrEmpty(sceneName)||(!sceneName.StartsWith("C3_",System.StringComparison.Ordinal) &&
           !sceneName.StartsWith("C2_Ruta_",System.StringComparison.Ordinal))||step==null||!step.marker)return null;
        if(step.marker.GetComponentInParent<XRayTarget>() || step.marker.GetComponentInChildren<XRayTarget>())return null;
        return step.marker;
    }
    void TraceClue(FirstPersonController player,ObjectiveStep step) {
        var marker=ClueFor(player.gameObject.scene.name,step);
        if(!marker || (marker.position-player.transform.position).sqrMagnitude>18f*18f){
            if(clue)clue.gameObject.SetActive(false);
            return;
        }
        if(!clue){
            var node=new GameObject("Piezas visibles con el visor");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(node,player.gameObject.scene);
            clue=node.AddComponent<XRayTarget>();clue.kind=XRayKind.Item;clue.offset=Vector3.up*.38f;
        }
        clue.transform.position=marker.position;
        var objective=step.objective?.ToLowerInvariant()??"";
        clue.label=objective.Contains("plano")?"PLANO":objective.Contains("puerta")||objective.Contains("paso")?"ACCESO":
           objective.Contains("registro")?"REGISTRO":"PIEZA / PISTA";
        clue.gameObject.SetActive(true);
    }
    static float AboveWater(Vector3 p) =>
        SewerWaterFx.Crossing(p+Vector3.up*1.05f,p-Vector3.up*.11f,out var impact)
            ? Mathf.Max(p.y,impact.y+.036f) : p.y;

    void Chevron(Vector3 center,Vector3 forward,Vector3 right) {
        int i=vertices.Count;
        vertices.Add(center+forward*.17f);
        vertices.Add(center-right*.185f-forward*.105f);
        vertices.Add(center-right*.125f-forward*.145f);
        vertices.Add(center+forward*.068f);
        vertices.Add(center+right*.125f-forward*.145f);
        vertices.Add(center+right*.185f-forward*.105f);
        for (int tri=0;tri<12;tri+=3) {
            indices.Add(i+ChevronTriangles[tri]);
            indices.Add(i+ChevronTriangles[tri+1]);
            indices.Add(i+ChevronTriangles[tri+2]);
        }
    }
    static readonly int[] ChevronTriangles={0,2,1,0,3,2,0,4,3,0,5,4};
    void OnDestroy(){
        foreach(var entry in new Object[]{layer,mesh,material,clue?clue.gameObject:null})if(entry){
            if(Application.isPlaying)Destroy(entry);else DestroyImmediate(entry);
        }
    }
}
}
