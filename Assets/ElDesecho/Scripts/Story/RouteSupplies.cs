using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Preserved from mission scripting: nothing at a cache is required for progression.
public static class RouteSupplies {
    static Material paint, safety, dark, brass, orange, blue;
    const string RootName="Puestos de suministros visibles";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bind() { SceneManager.sceneLoaded-=OnScene; SceneManager.sceneLoaded+=OnScene; }
    static void OnScene(Scene scene, LoadSceneMode mode) => Install(scene);
    public static Transform Install(Scene scene) {
        if (!scene.isLoaded || !scene.name.Contains("_Ruta_")) return null;
        if (!scene.name.StartsWith("C2_Ruta_",StringComparison.Ordinal)) {
            foreach(var sceneRoot in scene.GetRootGameObjects())
                foreach(var pickup in sceneRoot.GetComponentsInChildren<Interactable>(true))
                    if(pickup.give=="piedra,piedra,piedra") Highlight(pickup,"PIEDRAS");
            return null;
        }
        Transform markers=null;
        foreach(var g in scene.GetRootGameObjects()) {
            if(g.name==RootName)return g.transform;
            markers=markers ? markers : g.transform.Find("Suministros de ruta");
            if(!markers && g.name=="Suministros de ruta")markers=g.transform;
        }
        if(!markers || !Setup())return null;
        var root=new GameObject(RootName).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject,scene);
        Physics.SyncTransforms();
        for(int i=0;i<markers.childCount;i++) {
            var post=markers.GetChild(i);
            var forward=Vector3.ProjectOnPlane(post.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            var right=Vector3.Cross(Vector3.up,forward);
            var center=post.position;
            var from=center+Vector3.up*.78f;
            bool found=false; Vector3 point=default;
            foreach(float offset in new[]{1.18f,-1.18f,.82f,-.82f,0f}) {
                var target=center+right*offset;
                if(!scene.GetPhysicsScene().Raycast(target+Vector3.up*1.55f,Vector3.down,out var down,3.2f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || down.normal.y<.72f)continue;
                var shelf=down.point+Vector3.up*.68f;
                if(Physics.CheckSphere(shelf,.27f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                   Physics.Linecast(from,shelf,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                point=down.point;found=true;break;
            }
            if(!found)continue;
            var stand=new GameObject("Puesto de ruta "+(i+1)).transform;
            stand.SetParent(root,false);stand.SetPositionAndRotation(point,Quaternion.LookRotation(forward));
            if(i>0) {
                Scatter(stand,scene,i);
                continue;
            }
            Box(stand,"Caja recuperada",new Vector3(0,.23f,0),new Vector3(.76f,.46f,.46f),paint);
            Box(stand,"Borde superior",new Vector3(0,.471f,0),new Vector3(.82f,.035f,.52f),dark);
            for(int stripe=-2;stripe<=2;stripe++)
                Box(stand,"Pintura amarilla",new Vector3(stripe*.11f,.354f,-.238f),new Vector3(.044f,.109f,.01f),safety)
                   .transform.localRotation=Quaternion.Euler(0,0,-23);
            if(i==0) {
                var lens=Box(stand,"Tira de emergencia del primer puesto",new Vector3(-.17f,.85f,-.045f),new Vector3(.37f,.022f,.027f),safety);
                var lamp=lens.AddComponent<Light>(); lamp.type=LightType.Point;
                lamp.range=2.4f;lamp.intensity=.7f;lamp.color=new Color(.94f,.77f,.46f);lamp.shadows=LightShadows.None;
            }
            bool boost=i==1, medicine=i==3, batteries=!boost && !medicine;
            var rock=Pickup(stand,"Recoger piedras",scene.name+"/puesto/"+i+"/piedras","piedra,piedra,piedra",
                new Vector3(-.21f,.592f,-.095f),new Vector3(.33f,.23f,.30f));
            Highlight(rock,"PIEDRAS");
            if(i==0)rock.sayOnUse="Puedo lanzar una piedra lejos para que la criatura vaya hacia el ruido.";
            Sign(stand,"PIEDRAS",new Vector3(-.21f,.795f,-.235f),new Color(.88f,.75f,.37f));
            for(int j=0;j<3;j++) {
                var seat=new GameObject("Canto rodado").transform;
                seat.SetParent(rock.transform,false); seat.localPosition=new Vector3((j-1)*.085f,-.104f,j==1?.08f:-.015f);
                StoneVisual.Attach(seat,i+j,.113f+j*.012f,true);
            }
            if(boost) {
                Sign(stand,"ADRENALINA",new Vector3(.20f,.795f,-.235f),new Color(.98f,.65f,.29f));
                if(!Equipment.Adrenaline) {
                    var pick=Pickup(stand,"Recoger adrenalina",scene.name+"/puesto/"+i+"/adrenalina","adrenalina",
                        new Vector3(.21f,.529f,-.08f),new Vector3(.35f,.28f,.34f));
                    Box(stand,"Bandeja de adrenalina",new Vector3(.20f,.495f,-.08f),new Vector3(.26f,.024f,.22f),dark);
                    if(!AdrenalineSyringe.TryAttach(pick.transform))
                        Box(pick.transform,"Ampolla ambar",Vector3.zero,new Vector3(.18f,.045f,.045f),orange);
                }
            } else if(medicine) {
                Sign(stand,"ANTIDOTO",new Vector3(.20f,.795f,-.235f),new Color(.51f,.78f,1f));
                if(!Equipment.Antidote) {
                    var pick=Pickup(stand,"Recoger antidoto",scene.name+"/puesto/"+i+"/antidoto","antidoto",
                        new Vector3(.21f,.65f,-.08f),new Vector3(.35f,.36f,.34f));
                    if(!AntidoteBottle.TryAttach(pick.transform,stand.position.y+.492f))
                        Primitive(pick.transform,"Frasco azul",PrimitiveType.Cylinder,new Vector3(0,-.049f,0),new Vector3(.102f,.103f,.102f),blue);
                }
            } else if(batteries) {
                Sign(stand,"PILAS",new Vector3(.20f,.795f,-.235f),new Color(.86f,.80f,.57f));
                string id=scene.name+"/puesto/"+i+"/pilas";
                if(Equipment.PickedBattery(id))continue;
                var pair=Pickup(stand,"Recoger pilas",id,"pila",new Vector3(.21f,.584f,-.08f),
                    new Vector3(.33f,.22f,.31f));
                Highlight(pair,"PILAS");
                foreach(float side in new[]{-.047f,.047f}) {
                    Primitive(pair.transform,"Pila de repuesto",PrimitiveType.Cylinder,new Vector3(side,-.023f,0),new Vector3(.042f,.065f,.042f),brass);
                    Primitive(pair.transform,"Terminal",PrimitiveType.Cylinder,new Vector3(side,.048f,0),new Vector3(.023f,.008f,.023f),dark);
                }
            }
        }
        return root;
    }
    static void Scatter(Transform parent,Scene scene,int i) {
        float y=0;
        if(SewerWaterFx.Crossing(parent.position+Vector3.up*.78f,parent.position-Vector3.up*.08f,out var surface))
            y=Mathf.Max(0,Mathf.Min(.27f,surface.y-parent.position.y-.025f));
        var label=scene.name+"/puesto/"+i+"/";
        var rocks=Pickup(parent,"Recoger piedras",label+"piedras","piedra,piedra,piedra",
          new Vector3(-.18f,y+.12f,-.20f),new Vector3(.46f,.37f,.42f));
        Highlight(rocks,"PIEDRAS");
        for(int j=0;j<3;j++){
            var spot=new GameObject("Canto rodado suelto").transform;spot.SetParent(rocks.transform,false);
            spot.localPosition=new Vector3((j-1)*.088f,-.12f,j==1?.067f:-.018f);
            StoneVisual.Attach(spot,i+j,.13f-j*.01f,true);
        }
        bool boost=i==1, medicine=i==3, table=boost||medicine||i%2==0;
        float top=table?.43f:y;
        if(table){
            Box(parent,"Mesita de mantenimiento",new Vector3(.39f,.409f,.36f),new Vector3(.48f,.053f,.37f),paint);
            foreach(float dx in new[]{-.18f,.18f})foreach(float dz in new[]{-.13f,.13f})
                Box(parent,"Pata",new Vector3(.39f+dx,.20f,.36f+dz),new Vector3(.043f,.40f,.043f),dark);
        }
        if(boost && !Equipment.Adrenaline){
            var pick=Pickup(parent,"Recoger adrenalina",label+"adrenalina","adrenalina",new Vector3(.39f,top+.04f,.36f),new Vector3(.35f,.30f,.34f));
            Highlight(pick,"ADRENALINA");
            if(!AdrenalineSyringe.TryAttach(pick.transform))Box(pick.transform,"Ampolla ambar",Vector3.zero,new Vector3(.18f,.045f,.045f),orange);
        } else if(medicine && !Equipment.Antidote){
            var pick=Pickup(parent,"Recoger antidoto",label+"antidoto","antidoto",new Vector3(.39f,top+.171f,.36f),new Vector3(.35f,.36f,.34f));
            Highlight(pick,"ANTIDOTO");
            if(!AntidoteBottle.TryAttach(pick.transform,parent.position.y+top))
                Primitive(pick.transform,"Frasco azul",PrimitiveType.Cylinder,new Vector3(0,-.049f,0),new Vector3(.102f,.103f,.102f),blue);
        } else if(!boost && !medicine && !Equipment.PickedBattery(label+"pilas")) {
            var pair=Pickup(parent,"Recoger pilas",label+"pilas","pila",new Vector3(.37f,top+.094f,table?.36f:.08f),new Vector3(.38f,.32f,.34f));
            Highlight(pair,"PILAS");
            int pos=0;
            foreach(float side in new[]{-.055f,.059f}) {
                var casePart=Primitive(pair.transform,"Pila de repuesto",PrimitiveType.Cylinder,new Vector3(side,-.053f,pos==0?-.04f:.037f),
                    new Vector3(.043f,.06f,.043f),brass);
                casePart.transform.localRotation=Quaternion.Euler(90,0,18+pos*34);pos++;
            }
        }
    }
    public static void Highlight(Interactable pickup,string label) {
        if(!pickup)return;
        var tag=pickup.GetComponent<XRayTarget>();
        if(!tag)tag=pickup.gameObject.AddComponent<XRayTarget>();
        tag.kind=XRayKind.Item;tag.label=label;tag.offset=Vector3.up*.16f;
    }
    static Interactable Pickup(Transform parent,string label,string id,string give,Vector3 at,Vector3 size) {
        var o=new GameObject(label);o.transform.SetParent(parent,false);o.transform.localPosition=at;
        var box=o.AddComponent<BoxCollider>();box.isTrigger=true;box.size=size;
        var use=o.AddComponent<Interactable>();use.prompt=label;use.eventId=id;use.give=give;
        use.onlyWhenObjective=false;use.hideOnUse=true;return use;
    }
    static void Sign(Transform parent,string value,Vector3 at,Color color) {
        var plate=Box(parent,"Placa de inventario",at+new Vector3(0,-.035f,.015f),new Vector3(.379f,.105f,.034f),dark);
        Box(parent,"Soporte de placa",at+new Vector3(0,-.16f,.040f),new Vector3(.024f,.16f,.025f),dark);
        var o=new GameObject(value);o.transform.SetParent(parent,false);o.transform.localPosition=plate.transform.localPosition+Vector3.back*.028f;
        var label=o.AddComponent<TextMesh>();
        label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if(label.font)o.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
        label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;label.fontSize=52;
        label.characterSize=.019f;label.color=color;label.text=value;
        var b=o.GetComponent<MeshRenderer>().localBounds;
        float factor=Mathf.Min(.325f/Mathf.Max(.001f,b.size.x),.067f/Mathf.Max(.001f,b.size.y));
        o.transform.localScale=Vector3.one*Mathf.Min(1f,factor);
    }
    static GameObject Box(Transform parent,string label,Vector3 at,Vector3 size,Material mat) =>
        Primitive(parent,label,PrimitiveType.Cube,at,size,mat);
    static GameObject Primitive(Transform parent,string label,PrimitiveType kind,Vector3 at,Vector3 size,Material mat) {
        var o=GameObject.CreatePrimitive(kind);o.name=label;o.transform.SetParent(parent,false);
        o.transform.localPosition=at;o.transform.localScale=size;
        if(o.TryGetComponent<Collider>(out var c))c.enabled=false;
        var mesh=o.GetComponent<MeshRenderer>();mesh.sharedMaterial=mat;mesh.shadowCastingMode=ShadowCastingMode.Off;
        return o;
    }
    static bool Setup() {
        if(paint)return true;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader)return false;
        Material Make(string n,Color c,Color e) {
            var m=new Material(shader){name=n};m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.24f);
            if(e.maxColorComponent>0f){m.SetColor("_EmissionColor",e);m.EnableKeyword("_EMISSION");}return m;
        }
        paint=Make("Caja de suministros",new Color(.17f,.22f,.20f),Color.black);
        safety=Make("Pintura de puesto",new Color(.75f,.55f,.16f),new Color(.12f,.079f,.016f));
        dark=Make("Goma y acero pintado",new Color(.12f,.14f,.13f),Color.black);
        brass=Make("Pila de cobre",new Color(.69f,.38f,.14f),new Color(.06f,.023f,.005f));
        orange=Make("Ampolla ambar",new Color(.88f,.44f,.08f),new Color(.25f,.08f,.016f));
        blue=Make("Solucion azul",new Color(.13f,.56f,.79f),new Color(.047f,.20f,.32f));
        return true;
    }
}
}