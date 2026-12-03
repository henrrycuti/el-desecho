using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;

namespace ElDesecho {
// Present the three selected outcomes without touching the legacy Timeline.
public sealed class RouteEndingShot : MonoBehaviour {
    public const float Length=8.0f;
    Camera view;
    GameEnding outcome;
    Transform origin, creature, head, hand;
    GameObject actor;
    CaptureAvatar fallen;
    Light key, spill;
    Material glint;
    LineRenderer marks;
    Quaternion handBase;
    Vector3 handScale, standingPosition;
    Quaternion standingRotation;
    Vector3 neutralForward,neutralRight;
    readonly Dictionary<string,Transform> joints=new();
    readonly Dictionary<Transform,Quaternion> rest=new();
    float started, t;
    public float Age=>t;
    public Transform Actor=>actor ? actor.transform : null;
    public Camera View=>view;
    public Transform MainHand=>hand;
    public bool FallenVisible=>fallen;
    public bool CreatureRevealed=>outcome==GameEnding.Transformed&&creature&&creature.gameObject.activeSelf&&!actor.activeSelf;

    public static RouteEndingShot Open(Transform owner, GameEnding ending, Transform sourceCreature) {
        var stage=new GameObject("Cinematica 3D / "+ending);
        stage.transform.SetParent(owner,true);
        var shot=stage.AddComponent<RouteEndingShot>();
        if(shot.Setup(ending,sourceCreature))return shot;
        stage.SetActive(false);Destroy(stage);return null;
    }

    bool Setup(GameEnding ending,Transform sourceCreature) {
        outcome=ending;
        view=Camera.main;
        var prefab=Resources.Load<GameObject>(TripoJournalist.Folder+"Journalist");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        var set=FindSet(ending==GameEnding.Captured?"Tuneles":"Laboratorio clausurado");
        if(!view||!prefab||!shader||!set)return false;

        var spot=set.position+(ending==GameEnding.Captured?new Vector3(0,.04f,5.5f):new Vector3(0,.04f,-.95f));
        origin=new GameObject("Encuadre del periodista").transform;
        origin.SetParent(transform,true);origin.position=spot;
        actor=Instantiate(prefab,origin,false);actor.name="Periodista / modelo Tripo";
        foreach(var animator in actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;
        var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(!skin||!skin.sharedMesh)return false;
        foreach(var joint in actor.GetComponentsInChildren<Transform>(true)) {
            var n=joint.name;int i=n.LastIndexOf(':');
            if(i>=0)n=n.Substring(i+1);
            else if(n.StartsWith("mixamorig"))n=n.Substring(9).TrimStart('_');
            joints[n]=joint;rest[joint]=joint.localRotation;
        }
        head=Bone("Head");hand=Bone("LeftHand");
        var left=Bone("LeftArm");var right=Bone("RightArm");
        if(!head||!hand||!left||!right)return false;
        var height=WorldBodyBounds(skin).size.y;
        if(height<.001f)return false;
        actor.transform.localScale*=1.75f/height;
        var neutral=(right.position-left.position).normalized;
        var facing=Vector3.Cross(neutral,Vector3.up).normalized;
        var target=ending==GameEnding.Captured?Vector3.back:new Vector3(.20f,0,-1).normalized;
        origin.rotation=Quaternion.FromToRotation(facing,target);
        var body=WorldBodyBounds(skin);
        actor.transform.position+=spot-new Vector3(body.center.x,body.min.y,body.center.z);
        Debug.Log("FINAL_3D_BODY "+ending+" size="+body.size+" skinLayer="+skin.gameObject.layer+" cameraMask="+view.cullingMask);
        neutralRight=(right.position-left.position).normalized;
        neutralForward=Vector3.Cross(neutralRight,Vector3.up).normalized;
        handBase=hand.localRotation;handScale=hand.localScale;
        standingPosition=actor.transform.position;standingRotation=actor.transform.rotation;
        glint=new Material(shader){name="Material del periodista / final"};
        glint.SetTexture("_BaseMap",Resources.Load<Texture2D>(TripoJournalist.Folder+"BaseColor"));
        glint.SetTexture("_BumpMap",Resources.Load<Texture2D>(TripoJournalist.Folder+"Normal"));
        glint.EnableKeyword("_NORMALMAP");glint.SetFloat("_Smoothness",.25f);
        skin.sharedMaterial=glint;skin.updateWhenOffscreen=true;
        foreach(var renderer in actor.GetComponentsInChildren<Renderer>(true)){
            renderer.gameObject.layer=0;renderer.enabled=true;
        }
        view.cullingMask |= 1;

        if(ending==GameEnding.Captured) {
            foreach(Transform child in set)if(child.name.StartsWith("Soldado")||child.name=="Antidoto")child.gameObject.SetActive(false);
            UseCreature(FindEnemy(set,sourceCreature));
            key=Lamp(spot+new Vector3(-.7f,2.8f,-1.3f),new Color(.88f,.53f,.46f),6,5.8f);
        } else {
            foreach(Transform child in set)if(child.name=="Clausurado")child.gameObject.SetActive(false);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Piso de la salida";
            floor.transform.SetParent(transform,true);floor.transform.position=set.position+new Vector3(0,-.11f,-3);
            floor.transform.localScale=new Vector3(8,.2f,8);
            var tunnel=FindSet("Tuneles");
            if(tunnel)foreach(var floorArt in tunnel.GetComponentsInChildren<MeshRenderer>(true))
                if(floorArt.name=="Suelo"){floor.GetComponent<Renderer>().sharedMaterial=floorArt.sharedMaterial;break;}
            key=Lamp(spot+new Vector3(-.72f,2.15f,-2.05f),new Color(.73f,.83f,1),6,5.5f);
            Lamp(spot+new Vector3(1.8f,2.2f,.1f),new Color(.49f,.61f,.83f),5,2.8f);
            if(ending==GameEnding.Transformed) {
                UseCreature(sourceCreature);if(creature)creature.gameObject.SetActive(false);
                spill=Lamp(hand.position,new Color(.34f,1,.19f),1.4f,0);
                var lineShader=Shader.Find("Universal Render Pipeline/Unlit");
                if(lineShader) {
                    marks=new GameObject("Vetas en la mano").AddComponent<LineRenderer>();
                    marks.transform.SetParent(origin,true);
                    lineMat=new Material(lineShader);
                    lineMat.SetColor("_BaseColor",new Color(.40f,.83f,.12f));
                    marks.sharedMaterial=lineMat;marks.positionCount=4;marks.startWidth=.009f;marks.endWidth=.0025f;
                    marks.enabled=false;
                }
            }
        }
        var brain=view.GetComponent<CinemachineBrain>();if(brain)brain.enabled=false;
        view.fieldOfView=43f;
        started=Time.unscaledTime;
        Animate(0);
        Debug.Log("ROUTE_ENDING_3D_START "+outcome);
        return true;
    }

    Material lineMat;
    Transform FindSet(string name) {
        foreach(var root in gameObject.scene.GetRootGameObjects()){
            var set=root.transform.Find(name);
            if(set)return set;
        }
        return null;
    }
    void UseCreature(Transform specimen){
        if(!specimen)return;
        creature=specimen;
        creature.gameObject.SetActive(true);
        foreach(var script in creature.GetComponentsInChildren<CreatureBrain>(true))script.enabled=false;
        foreach(var driver in creature.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))driver.enabled=false;
    }
    static Transform FindEnemy(Transform set,Transform supplied){
        if(supplied)return supplied;
        foreach(Transform child in set)if(child.GetComponentInChildren<SkinnedMeshRenderer>(true)&&!child.name.StartsWith("Soldado"))return child;
        return null;
    }
    Light Lamp(Vector3 at,Color c,float range,float strength){
        var l=new GameObject("Luz de plano").AddComponent<Light>();l.transform.SetParent(transform,true);l.transform.position=at;
        l.type=LightType.Point;l.color=c;l.range=range;l.intensity=strength;return l;
    }
    static Bounds WorldBodyBounds(SkinnedMeshRenderer renderer){
        var baked=new Mesh();renderer.BakeMesh(baked);
        var vertices=baked.vertices;
        var bounds=new Bounds(renderer.transform.position,Vector3.zero);
        if(vertices.Length>0){
            bounds=new Bounds(renderer.transform.TransformPoint(vertices[0]),Vector3.zero);
            foreach(var v in vertices)bounds.Encapsulate(renderer.transform.TransformPoint(v));
        }
        Destroy(baked);
        return bounds;
    }
    Transform Bone(string n)=>joints.TryGetValue(n,out var x)?x:null;
    void Aim(string a,string b,Vector3 d,float k=1f) {
        var x=Bone(a);var y=Bone(b);
        if(x&&y&&d.sqrMagnitude>.001f)x.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(y.position-x.position,d),k)*x.rotation;
    }
    static float Beat(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    void Update(){if(actor&&view)Animate(Time.unscaledTime-started);}
    void Animate(float elapsed){
        t=elapsed;
        var u=Vector3.up;var f=neutralForward;var r=neutralRight;
        var at=origin.position;
        foreach(var item in rest)if(item.Key)item.Key.localRotation=item.Value;
        hand.localScale=handScale;
        Vector3 aim,eye;
        if(outcome==GameEnding.Captured) {
            float lunge=Beat(1.0f,2.68f,t), fall=Beat(1.9f,3.50f,t);
            Aim("LeftArm","LeftForeArm",-r*.38f-u*.72f+f*.49f);
            Aim("LeftForeArm","LeftHand",-r*.28f+u*.17f+f,lunge*.65f+.35f);
            Aim("RightArm","RightForeArm",r*.31f-u*.9f+f*.22f);
            Aim("RightForeArm","RightHand",r*.10f-u*.52f+f*.43f);
            actor.transform.rotation=Quaternion.AngleAxis(-fall*77,r)*standingRotation;
            actor.transform.position=standingPosition+f*(fall*.42f)+u*(fall*.27f);
            if(creature) {
                creature.position=at-f*(3.4f-2.05f*lunge)+u*.04f;creature.rotation=Quaternion.LookRotation(f,Vector3.up);
                creature.localScale=Vector3.one*(.57f+lunge*.13f);
            }
            if(t>=3.45f&&!fallen) {
                fallen=CaptureAvatar.Put(at+f*.44f,-f,null,creature);
                if(fallen)actor.SetActive(false);
            }
            float pull=Beat(3.4f,7.65f,t);
            aim=fallen?fallen.BodyBounds.center:at+u*Mathf.Lerp(1.04f,.42f,fall);
            eye=aim+f*Mathf.Lerp(2.0f,1.34f,pull)+r*Mathf.Lerp(.81f,1.15f,pull)+u*Mathf.Lerp(.64f,1.94f,pull);
            view.fieldOfView=Mathf.Lerp(46,58,pull);
            key.intensity=5.8f*Mathf.Lerp(1,.75f,fall);
        } else {
            bool infection=outcome==GameEnding.Transformed;
            float reach=infection?Beat(.55f,2.3f,t):Beat(1.15f,2.8f,t);
            float second=infection?Beat(2.4f,6.6f,t):Beat(2.8f,5.7f,t);
            float shake=Mathf.Sin(t*14f)*(infection?second*.052f:second*.019f);
            var elbow=Bone("LeftForeArm");
            Aim("LeftArm","LeftForeArm",Vector3.Lerp(-r*.20f-u,-r*(infection?.28f:.57f)-u*.62f+f*(infection?.64f:.15f),reach));
            if(elbow)Aim("LeftForeArm","LeftHand",Vector3.Lerp(-u+f*.12f,infection?u*.72f+f*.64f+r*.18f:
                head.position-r*.105f+u*.02f-elbow.position,reach)+r*shake);
            Aim("RightArm","RightForeArm",r*.19f-u);
            Aim("RightForeArm","RightHand",r*.10f-u+f*.13f);
            head.rotation=Quaternion.AngleAxis(infection?-18f*reach:16f*reach,r)*
                Quaternion.AngleAxis(infection?-20f*reach:-22f*second+Mathf.Sin(t*2)*reach*6,u)*head.rotation;
            if(infection) {
                hand.localRotation=handBase*Quaternion.Euler(shake*180,second*21,-second*14);
                hand.localScale=Vector3.Scale(handScale,new Vector3(1+.23f*second,1+.20f*second,1+.18f*second));
                spill.transform.position=hand.position+f*.16f;spill.intensity=second*5.2f;
                if(marks&&Bone("LeftHandIndex2")) {
                    marks.enabled=second>.25f;
                    marks.SetPosition(0,hand.position+f*.037f-u*.018f);
                    marks.SetPosition(1,Vector3.Lerp(hand.position,Bone("LeftHandIndex2").position,.33f)+f*.039f);
                    marks.SetPosition(2,Vector3.Lerp(hand.position,Bone("LeftHandIndex2").position,.64f)+f*.030f+r*.009f);
                    marks.SetPosition(3,Bone("LeftHandIndex2").position+f*.012f);
                }
            }
            float close=Beat(.22f,7.5f,t);
            aim=infection?Vector3.Lerp(at+u*1.08f,Vector3.Lerp(head.position,hand.position,.40f),.55f*close):
                at+u*Mathf.Lerp(1.05f,1.42f,close);
            eye=aim+f*Mathf.Lerp(3.6f,infection?2.1f:2.5f,close)+r*Mathf.Lerp(.72f,-.33f,close)+u*.09f;
            view.fieldOfView=infection?42:40;
            if(infection&&creature&&t>=6.94f){
                actor.SetActive(false);if(marks)marks.enabled=false;
                creature.gameObject.SetActive(true);
                creature.SetPositionAndRotation(at,Quaternion.LookRotation(f));
                creature.localScale=Vector3.one*(.47f+.10f*Beat(6.94f,9.15f,t));
                key.color=new Color(.43f,.76f,.60f);
                aim=at+u*1.03f;
                eye=aim+f*2.67f+r*.45f+u*.15f;
                spill.intensity=0;
            }
        }
        view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye,Vector3.up));
    }
    void OnDestroy(){if(glint)Destroy(glint);if(lineMat)Destroy(lineMat);}
}
}
