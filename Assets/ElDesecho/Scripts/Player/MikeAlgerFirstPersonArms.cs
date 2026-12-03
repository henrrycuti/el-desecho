
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
// Both grips use the same mesh and atlas as the player's Mike Alger character.
// Parent them under the existing props so their animation remains authoritative.
[DisallowMultipleComponent]
public sealed class MikeAlgerFirstPersonArms : MonoBehaviour {
    public const string TexturePath="ViewModels/MikeAlgerArms/MikeAlger_Atlas";
    public const string TorchPose="ViewModels/MikeAlgerArms/MikeTorchArms";
    public const string CameraPose="ViewModels/MikeAlgerArms/MikeCameraArms";
    public const string TorchRig="Brazo y linterna 3D";
    public const string CameraRig="Camara de evidencia 3D";
    public const string ModelName="Brazos Mike Alger FP";
    public const string GesturePose="ViewModels/MikeAlgerArms/MikeGestureArms";
    Material fabric;
    bool torchOnRight;
    TripoJournalist leftGesture; TripoHandProps heldProps;
    Transform gestureRig;
    FirstPersonController controller;
    int previousStones, kind;
    float began=-10f;

    public void Install(FirstPersonController player) {
        if(!player || !player.head || fabric) return;
        controller=player;
        previousStones=Equipment.Stones;
        var atlas=Resources.Load<Texture2D>(TexturePath);
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!atlas || !shader) return;
        fabric=new Material(shader) {name="Mike Alger / atlas original"};
        fabric.SetTexture("_BaseMap",atlas);
        fabric.SetColor("_BaseColor",new Color(.91f,.91f,.89f));
        fabric.SetFloat("_Smoothness",.22f);
        fabric.EnableKeyword("_EMISSION");
        fabric.SetTexture("_EmissionMap",atlas);
        fabric.SetColor("_EmissionColor",new Color(.17f,.17f,.16f));

        var torch=player.head.Find(TorchRig);
        if(TripoJournalist.Mount(torch,"Right",0) || BamenEquipmentGrip.Mount(torch,true,ModelName)) {
            torchOnRight=true;
            var prior= torch.Find("Guante descargado");
            if(prior) prior.gameObject.SetActive(false);
        } else if(Mount(torch,TorchPose,3)) {
            // Reflect the baked grip and its prop together; keep the world flashlight beam untouched.
            torch.localScale = new Vector3(-1f,1f,1f);
            torchOnRight = true;
            var prior= torch.Find("Guante descargado");
            if(prior) prior.gameObject.SetActive(false);
            // Only the rendered tool moves. The scene flashlight beam and aim do not.
            foreach(Transform child in torch) {
                if(child.TryGetComponent<MeshRenderer>(out _))
                    child.localPosition+=new Vector3(-.197f,.015f,.012f);
                else if(child.TryGetComponent<Light>(out _))
                    child.localPosition+=new Vector3(-.165f,.020f,.005f);
            }
        }

        var cam=player.head.GetComponentInChildren<Camera>(true);
        var cameraRig=cam ? cam.transform.Find(CameraRig) : null;
        if(cameraRig && TripoJournalist.Mount(cameraRig,"Left",1)) player.EvidenceCamera.UseLeftHand=true;
        else if(cameraRig && !BamenEquipmentGrip.Mount(cameraRig,false,ModelName))
            Mount(cameraRig,CameraPose,5);
        gestureRig=new GameObject("Gesto de la mano derecha").transform;
        gestureRig.SetParent(player.head,false);
        leftGesture=TripoJournalist.Mount(gestureRig,"Left",2); if(leftGesture) heldProps=leftGesture.gameObject.AddComponent<TripoHandProps>();
        if(!leftGesture && torchOnRight) gestureRig.localScale = new Vector3(-1f,1f,1f);
        if(!leftGesture) Mount(gestureRig,GesturePose,2);
        gestureRig.gameObject.SetActive(false);
    }

    bool Mount(Transform tool,string resource,int count) {
        if(!tool || tool.Find(ModelName)) return false;
        var model=Resources.Load<GameObject>(resource);
        if(!model) return false;
        var grip=Instantiate(model,tool,false);
        var renderers=grip.GetComponentsInChildren<MeshRenderer>(true);
        if(renderers.Length!=count) {
            if(Application.isPlaying) Destroy(grip); else DestroyImmediate(grip);
            return false;
        }
        grip.name=ModelName;
        foreach(var r in renderers) {
            r.sharedMaterial=fabric;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.renderingLayerMask=1u<<7;
            r.lightProbeUsage=LightProbeUsage.Off;
        }
        return true;
    }

    void OnEnable() => StoryEvents.Raised+=OnStory;
    void OnDisable() => StoryEvents.Raised-=OnStory;
    void OnStory(string id) {
        if(id=="gafas-usadas") Play(2,"gafas");
        else if(id=="adrenalina-usada") Play(4,"adrenalina");
        else if(id=="antidoto-usado") Play(5,"antidoto");
    }
    public void Reach(Interactable focus=null) {
        if(!focus) { Play(1); return; }
        string action=(focus.prompt+" "+focus.give+" "+focus.eventId+" "+focus.name).ToLowerInvariant();
        if(action.Contains("llave")) Play(!string.IsNullOrEmpty(focus.give) ? 7:8,"llave");
        else if(action.Contains("pila") || action.Contains("bater")) Play(7,"pila");
        else if(action.Contains("piedra")) Play(7,"piedra");
        else if(action.Contains("gps")) Play(7);
        else if(action.Contains("puerta") || action.Contains("compuerta") || action.Contains("reja") || action.Contains("casillero")) Play(6);
        else Play(1);
    }
    void Play(int mode,string prop=null) {
        if(!gestureRig || (controller.EvidenceCamera && controller.EvidenceCamera.RaiseAmount>.72f)) return;
        controller.GpsDevice?.StowForInteraction(); kind=mode; began=Time.unscaledTime; if(leftGesture) { gestureRig.gameObject.SetActive(true); leftGesture.PoseGesture(kind); heldProps.Show(leftGesture.GripPoint,prop); }
    }
    void LateUpdate() {
        if(!gestureRig) return;
        int count=Equipment.Stones;
        if(count<previousStones) Play(3,"piedra");
        previousStones=count;
        float duration=kind==2?.54f:kind==3||kind==5?.37f:kind==4?.66f:kind==8?.50f:kind==6?.50f:.40f;
        float t=(Time.unscaledTime-began)/duration;
        if(t>=1 || kind==0) { gestureRig.gameObject.SetActive(false); return; }
        if(!gestureRig.gameObject.activeSelf) gestureRig.gameObject.SetActive(true);
        if (heldProps && (kind==3 || kind==5) && t>.55f) heldProps.Show(leftGesture.GripPoint,null);
        float k=kind==1 || kind==6 ? Mathf.SmoothStep(0,1,Mathf.Min(t/.42f,(1-t)/.58f)) : Mathf.Sin(Mathf.Clamp01(t)*Mathf.PI);
        var rest=new Vector3(.047f,-.22f,.015f);
        var peak=kind==2?new Vector3(-.042f,.132f,-.006f):kind==3?
            new Vector3(-.018f,.029f,.059f):kind==6?new Vector3(-.012f,-.036f,.047f):kind==1?new Vector3(-.009f,-.044f,.039f):new Vector3(-.022f,.008f,.068f);
        // The hand that isn't holding the torch performs the equipment gestures.
        float side= torchOnRight ? -1f : 1f;
        var position=Vector3.Lerp(rest,peak,k);
        position.x *= side;
        gestureRig.localPosition=position;
        gestureRig.localRotation=Quaternion.Euler((kind==2?-13f:kind==3?-23f:6f)*k, -9f*k*side,(kind==2?-14f:-4f)*k*side);
    }

    void OnDestroy() {
        if(fabric) {
            if(Application.isPlaying) Destroy(fabric); else DestroyImmediate(fabric);
        }
    }
}
}
