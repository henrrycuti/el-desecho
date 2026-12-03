using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class WoundedScientistGesture : MonoBehaviour {
    public const string ReachShape="Alcanzar";
    const string Asset="Characters/WoundedScientist/CientificoHeridoGestos";
    SkinnedMeshRenderer skin;
    int reach, left, right, nod, breath;
    float began=-1, reachNow,gazeNow,nodNow;

    public static WoundedScientistGesture Attach(Transform visual) {
        if (!visual) return null;
        if (visual.TryGetComponent<WoundedScientistGesture>(out var old)) return old;
        var fallback=visual.GetComponentInChildren<MeshRenderer>(true);
        var model=Resources.Load<GameObject>(Asset);
        if (!fallback || !model) return null;
        var instance=Instantiate(model,visual,false);
        instance.name="Cientifico con gestos";
        var art=instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var filter=instance.GetComponentInChildren<MeshFilter>(true);
        var mesh=art ? art.sharedMesh : filter ? filter.sharedMesh : null;
        if (!mesh || Shape(mesh,ReachShape)<0) {
            instance.SetActive(false);
            if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance);
            return null;
        }
        var gesture=visual.gameObject.AddComponent<WoundedScientistGesture>();
        if (!art) {
            // Unity allows only one Renderer on an object. The imported MeshRenderer
            // stays as a disabled source; a zero-offset child receives the blend shapes.
            var animated=new GameObject("Malla animada del cientifico");
            animated.layer=filter.gameObject.layer;
            animated.transform.SetParent(filter.transform,false);
            art=animated.AddComponent<SkinnedMeshRenderer>();
            art.sharedMesh=mesh;
        }
        // Keep the imported variant at the authored physical size and anchor. Blender/Unity
        // may place FBX units on the model transform rather than on the vertex coordinates.
        var rest=WorldBounds(mesh.bounds,art.transform);
        var original=fallback.bounds;
        if(rest.size.y>.001f && original.size.y>.001f) {
            float align=original.size.y/rest.size.y;
            if(Mathf.Abs(align-1f)>.001f) instance.transform.localScale*=align;
            rest=WorldBounds(mesh.bounds,art.transform);
            instance.transform.position+=original.center-rest.center;
        }
        art.sharedMaterial=fallback.sharedMaterial;
        art.shadowCastingMode=ShadowCastingMode.Off;
        var cull=mesh.bounds;
        cull.Expand(.44f);
        art.localBounds=cull;
        if (filter && filter.TryGetComponent<MeshRenderer>(out var duplicate)) duplicate.enabled=false;
        fallback.enabled=false;
        gesture.skin=art;
        gesture.reach=Shape(mesh,ReachShape);
        gesture.left=Shape(mesh,"MirarIzquierda");
        gesture.right=Shape(mesh,"MirarDerecha");
        gesture.nod=Shape(mesh,"Asentir");
        gesture.breath=Shape(mesh,"Respirar");
        return gesture;
    }

    public static Bounds WorldBounds(Bounds local,Transform basis) {
        var world=new Bounds(basis.TransformPoint(local.center),Vector3.zero);
        var min=local.min;var max=local.max;
        for(int i=0;i<8;i++)
            world.Encapsulate(basis.TransformPoint(new Vector3((i&1)==0?min.x:max.x,(i&2)==0?min.y:max.y,(i&4)==0?min.z:max.z)));
        return world;
    }

    static int Shape(Mesh mesh,string key) {
        int found=mesh.GetBlendShapeIndex(key);
        if(found>=0) return found;
        for(int i=0;i<mesh.blendShapeCount;i++)
            if(mesh.GetBlendShapeName(i).EndsWith("."+key,System.StringComparison.Ordinal)) return i;
        return -1;
    }

    public void RequestHelp() { began=Time.time; }

    public void EndRequest() {
        began=-1;
    }

    void LateUpdate() {
        if (!skin || Time.deltaTime<=0) return;
        var player=FirstPersonController.Current;
        var objectives=ObjectiveManager.Instance;
        var local=player ? transform.InverseTransformPoint(player.head ? player.head.position : player.transform.position) : Vector3.zero;
        float angle=local.sqrMagnitude<=16f && local.z>0 ? Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg : 0;
        float turn=Mathf.Clamp(angle/38f,-1,1)*.8f;
        bool talking=objectives && objectives.InDialogue && objectives.Current?.objective=="Escucha al cientifico";
        float age=began>=0 && talking ? Time.time-began : 10f;
        float arm=HelpEnvelope(age);
        if (talking && objectives.Subtitle==Chapter1Sequence.ScientistDirections && age<1.25f) arm*=.70f;
        float response=1f-Mathf.Exp(-Time.deltaTime*10f);
        reachNow=Mathf.Lerp(reachNow,arm,response);
        gazeNow=Mathf.Lerp(gazeNow,turn,response);
        nodNow=Mathf.Lerp(nodNow,talking ? .14f+.12f*Mathf.Sin(Time.time*5f) : .15f,response);
        PreviewMotion(reachNow,gazeNow,nodNow,.38f+.30f*Mathf.Sin(Time.time*3.2f));
    }

    public static float HelpEnvelope(float age) {
        if (age<0 || age>2.65f) return 0;
        return .84f*Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.49f))
            *(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.76f)/1.89f)));
    }

    public void PreviewMotion(float arm,float look,float dip,float breathing) {
        Apply(reach,arm); Apply(left,-look); Apply(right,look); Apply(nod,dip); Apply(breath,breathing);
    }

    void Apply(int shape,float amount) {
        if (skin && shape>=0) skin.SetBlendShapeWeight(shape,Mathf.Clamp01(amount)*100f);
    }
}
}
