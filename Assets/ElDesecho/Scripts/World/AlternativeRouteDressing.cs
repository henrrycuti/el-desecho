using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public sealed class AlternativeRouteDressing : MonoBehaviour {
    const string RootName="Vestigios de la ruta";
    readonly List<Material> paint=new();
    static readonly Vector3[] Sides={Vector3.forward,Vector3.right,Vector3.back,Vector3.left};
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded-=Loaded;
        SceneManager.sceneLoaded+=Loaded;
    }
    static void Loaded(Scene scene,LoadSceneMode mode) { Install(scene); }
    public static AlternativeRouteDressing Install(Scene scene) {
        int style=scene.name.EndsWith("_Ruta_Ventilation")?1:scene.name.EndsWith("_Ruta_Service")?2:scene.name.EndsWith("_Ruta_Drainage")?3:0;
        if(!scene.isLoaded || style==0) return null;
        var tunnels=scene.GetRootGameObjects().Select(x=>x.transform.Find("Alcantarilla")).FirstOrDefault(x=>x);
        if(!tunnels) return null;
        var old=tunnels.Find(RootName);
        if(old) return old.GetComponent<AlternativeRouteDressing>();
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) return null;
        var group=new GameObject(RootName);
        group.transform.SetParent(tunnels,false);
        var d=group.AddComponent<AlternativeRouteDressing>();
        d.Build(tunnels,shader,style);
        return d;
    }
    void Build(Transform tunnels,Shader shader,int style) {
        var metal=Mat(shader,"Chapa humeda",new Color(.26f,.27f,.235f),"Sewer/Pipes/CoatedMetalPaint_Rusted_DIF");
        var iron=Mat(shader,"Malla de mantenimiento",new Color(.48f,.48f,.43f),null);
        var fence=StreetFenceVisual.MakeMaterial();
        if(fence) paint.Add(fence);
        var fungi=Mat(shader,"Poliporo",new Color(.78f,.69f,.49f),"Sewer/PlantLife/ShelfMushroom_Albedo");
        var leaf=Mat(shader,"Vegetación húmeda",new Color(.20f,.31f,.18f),null);
        var cells=tunnels.Cast<Transform>().Where(x=>x.name.StartsWith("Celda ")&&x.Find("Suelo")).ToArray();
        var positions=new HashSet<Vector3>(cells.Select(c=>c.position));
        var caches=tunnels.parent.Find("Suministros de ruta");
        var critical=tunnels.parent.GetComponentsInChildren<Interactable>().Select(x=>x.transform.position)
            .Concat(caches ? caches.Cast<Transform>().Select(x=>x.position) : Enumerable.Empty<Vector3>()).ToArray();
        var taken=new List<Vector3>();
        Physics.SyncTransforms();
        foreach(var tile in cells.OrderBy(t=>((int)t.position.x*151+(int)t.position.z*41+style*311)&1023)) {
            if(taken.Count>=8) break;
            if(taken.Any(x=>(x-tile.position).sqrMagnitude<114) || critical.Any(x=>(x-tile.position).sqrMagnitude<19)) continue;
            var direction=Sides.FirstOrDefault(v=>!positions.Contains(tile.position+v*6f));
            if(direction==Vector3.zero) continue;
            var floor=tile.Find("Suelo").GetComponent<Collider>();
            if(!floor) continue;
            var basePos=tile.position+direction*1.66f;
            basePos.y=floor.bounds.max.y;
            var wet=tile.Find("Agua profunda")??tile.Find("Agua");
            var water=wet?wet.GetComponent<Renderer>():null;
            float waterY=water&&water.enabled?water.bounds.max.y:basePos.y;
            var facing=Quaternion.LookRotation(-direction);
            if(Physics.CheckBox(basePos+Vector3.up*.72f,new Vector3(.81f,.62f,.58f),facing,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
            var pocket=new GameObject("Lateral "+(taken.Count+1)).transform;
            pocket.SetParent(transform,false);
            pocket.SetPositionAndRotation(basePos,facing);
            var index=taken.Count;
            var localY=Mathf.Max(0f,waterY-basePos.y);
            if(index==0 || (style==2&&index==7)) BuildShelter(pocket,metal,style);
            else if(index==1) {
                float top = localY>.05f ? localY+.025f : .023f;
                Cube(pocket,"Base de mantenimiento",new Vector3(0,top*.5f,0),new Vector3(1.78f,top,.69f),metal);
                WhiteMaskedScientist.Place(pocket,pocket.position+Vector3.up*top,(facing*Quaternion.Euler(0,90,0)).eulerAngles.y,style==2);
            } else if(index==2 || index==6) {
                Asset(pocket,"Sewer/PlantLife/ShelfMushroom",new Vector3(.21f,.88f,-.50f),new Vector3(.58f,.29f,.42f),Quaternion.Euler(0,0,-12),fungi);
                Asset(pocket,"Street/Industrial/PlantA",new Vector3(-.40f,localY,-.26f),new Vector3(.37f,.46f,.39f),Quaternion.identity,leaf);
            } else if(index==3 || index==7) {
                Asset(pocket,style==2?"Sewer/Pipes/DesgarradoB":"Sewer/Pipes/DesgarradoA",
                    new Vector3(-.14f,localY+.22f,-.25f),new Vector3(.94f,.43f,.56f),Quaternion.Euler(0,90,-13),metal);
            } else {
                Asset(pocket,"Street/Fence/RejaModular",new Vector3(0,localY,-.43f),new Vector3(1.50f,1.20f,.11f),Quaternion.identity,fence?fence:iron);
                var rail=Cube(pocket,"Alambre superior",new Vector3(0,localY+1.22f,-.35f),new Vector3(1.51f,.014f,.015f),iron);
                for(int b=0;b<7;b++) Cube(pocket,"Púa roma de utilería",new Vector3(-.64f+.21f*b,localY+1.22f,-.35f),new Vector3(.015f,.10f,.017f),iron)
                    .transform.localRotation=Quaternion.Euler(38,0,b%2==0?43:-43);
            }
            taken.Add(tile.position);
        }
    }
    void BuildShelter(Transform pocket,Material material,int style) {
        var hide=new GameObject(style==2?"Almacén de servicio":"Contenedor de refugio").transform;
        hide.SetParent(pocket,false);
        Cube(hide,"Techo",new Vector3(0,1.24f,0),new Vector3(1.58f,.12f,1.02f),material);
        Cube(hide,"Fondo",new Vector3(0,.61f,-.49f),new Vector3(1.58f,1.22f,.07f),material);
        foreach(int side in new[]{-1,1}) {
            Cube(hide,"Panel",new Vector3(.73f*side,.61f,0),new Vector3(.10f,1.22f,1.01f),material);
            for(int i=0;i<3;i++) Cube(hide,"Refuerzo",new Vector3(.78f*side,.61f,-.34f+i*.29f),new Vector3(.06f,1.18f,.07f),material);
        }
        var zone=new GameObject("Refugio para agacharse");
        zone.transform.SetParent(hide,false);zone.transform.localPosition=new Vector3(0,.54f,-.16f);
        var box=zone.AddComponent<BoxCollider>();box.isTrigger=true;box.size=new Vector3(1.17f,1.08f,.62f);
        var tag=zone.AddComponent<HidingSpot>();tag.needsCrouch=true;tag.label="dentro del contenedor";
    }
    Material Mat(Shader shader,string title,Color tint,string tex) {
        var m=new Material(shader){name=title,enableInstancing=true};
        m.SetColor("_BaseColor",tint); m.SetFloat("_Smoothness",.29f);
        if(tex!=null)m.SetTexture("_BaseMap",Resources.Load<Texture2D>(tex));
        paint.Add(m);return m;
    }
    static void Asset(Transform parent,string path,Vector3 pos,Vector3 size,Quaternion rot,Material m) {
        var resource=Resources.Load<GameObject>(path);if(!resource)return;
        var v=new GameObject(resource.name).transform;v.SetParent(parent,false);
        var view=Instantiate(resource,v,false);
        foreach(var c in view.GetComponentsInChildren<Collider>(true))c.enabled=false;
        var rs=view.GetComponentsInChildren<MeshRenderer>();if(rs.Length==0)return;
        var box=rs[0].bounds;
        foreach(var r in rs){box.Encapsulate(r.bounds);r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;}
        var worldScale=new Vector3(size.x/Mathf.Max(.01f,box.size.x),size.y/Mathf.Max(.01f,box.size.y),size.z/Mathf.Max(.01f,box.size.z));
        var center=v.InverseTransformPoint(box.center);
        if(Mathf.Abs(v.forward.x)>.5f)(worldScale.x,worldScale.z)=(worldScale.z,worldScale.x);
        view.transform.localPosition-=center-Vector3.up*(box.size.y*.5f);
        v.localPosition=pos;v.localRotation=rot;v.localScale=worldScale;
    }
    static GameObject Cube(Transform parent,string name,Vector3 pos,Vector3 size,Material m) {
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(parent,false);
        o.transform.localPosition=pos;o.transform.localScale=size;
        var c=o.GetComponent<Collider>();c.enabled=false;
        if(Application.isPlaying)Destroy(c);else DestroyImmediate(c);
        var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;return o;
    }
    void OnDestroy(){foreach(var m in paint)if(m){if(Application.isPlaying)Destroy(m);else DestroyImmediate(m);}}
}
}
