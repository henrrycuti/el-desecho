using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Linq;

namespace ElDesecho {
// Shallow service containers use the existing HidingSpot rule, never alter navigation or story.
public sealed class SewerContainerHides : MonoBehaviour {
    public const string ContainerName = "Contenedor refugio";
    readonly List<UnityEngine.Object> owned = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }
    static void Loaded(Scene scene, LoadSceneMode _) { Install(scene); }

    public static SewerContainerHides Install(Scene scene) {
        if (scene.name != "C3_Investigacion" || !scene.isLoaded) return null;
        var tunnel = scene.GetRootGameObjects().Select(r=>r.transform.Find("Alcantarilla")).FirstOrDefault(x=>x);
        if (!tunnel) return null;
        var existing = tunnel.Find("Contenedores de servicio");
        if (existing) return existing.GetComponent<SewerContainerHides>();
        var holder = new GameObject("Contenedores de servicio");
        holder.transform.SetParent(tunnel,false);
        var install = holder.AddComponent<SewerContainerHides>();
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader) install.Build(tunnel,shader);
        return install;
    }

    void Build(Transform tunnel,Shader shader) {
        var shell = Make(shader,new Color(.235f,.20f,.133f),.38f,.48f);
        var rib = Make(shader,new Color(.30f,.255f,.171f),.26f,.52f);
        var inside = Make(shader,new Color(.081f,.09f,.077f),.68f,.28f);
        var handles = Make(shader,new Color(.54f,.40f,.139f),.24f,.44f);
        var sample = tunnel.GetComponentsInChildren<MeshRenderer>()
                          .FirstOrDefault(x=>x.name=="Tuberia vertical" && x.sharedMaterial
                            && x.sharedMaterial.HasProperty("_BaseMap") && x.sharedMaterial.GetTexture("_BaseMap"));
        if (sample) {
            shell.SetTexture("_BaseMap",sample.sharedMaterial.GetTexture("_BaseMap"));
            rib.SetTexture("_BaseMap",sample.sharedMaterial.GetTexture("_BaseMap"));
        }

        var canvas = Make(shader,new Color(.35f,.35f,.337f),.015f,.88f);
        var seam = Make(shader,new Color(.305f,.307f,.292f),.01f,.88f);
        int count = 0;
        Physics.SyncTransforms();
        foreach(var p in new[] {
            (x:7,y:2, inward:Vector3.right),
            (x:8,y:7, inward:Vector3.back),
            (x:15,y:5, inward:Vector3.back),
            (x:9,y:1,inward:Vector3.back),
            (x:13,y:1,inward:Vector3.back),
            (x:8,y:9,inward:Vector3.back)
        }) {
            var tile = tunnel.Find("Celda " + p.x + "," + p.y);
            if (!tile) continue;
            var rotation = Quaternion.LookRotation(p.inward);
            foreach(var offset in new[]{.42f,-.44f,0f}) {
                var pos = tile.position - p.inward*1.59f + rotation*Vector3.right*offset;
                if (Physics.OverlapBox(pos + Vector3.up*.65f,new Vector3(.84f,.56f,.665f),
                     rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).Length!=0) continue;
                var go = new GameObject(ContainerName);
                go.transform.SetParent(transform,false);
                go.transform.SetPositionAndRotation(pos,rotation);
                BuildUnit(go.transform,shell,rib,inside,handles);
                if (count==0) {
                    var wet=tile.Find("Agua")?.GetComponent<Renderer>();
                    float surface = wet && wet.enabled ? wet.bounds.max.y - go.transform.position.y : 0f;
                    AddTraces(go.transform,canvas,seam,inside,surface);
                }
                ++count;
                break;
            }
            if (count>=3) break;
        }
    }

    void AddTraces(Transform container,Material canvas,Material seam,Material pad,float wetSurface) {
        var rest=new GameObject("Persona inmóvil tras el panel").transform;
        rest.SetParent(container,false);
        // The visible sewer water is usually 0.13 m above the collision floor.
        // Use a rear storage sleeper actually rooted below it, not suspended cloth.
        float top = Mathf.Max(.076f,wetSurface+.062f);
        const float depth=-.415f;
        Plate(container,"Tarima baja del fondo",new Vector3(0,top*.5f,depth),new Vector3(1.42f,top,.42f),pad,false);
        rest.localPosition=new Vector3(0,top+.002f,depth);
        // A single low, draped cloth with weighted edges. No features, stains or collision.
        var ribs=new[] {
            (-.665f,.028f,.015f),(-.606f,.104f,.059f),(-.529f,.139f,.104f),
            (-.441f,.160f,.158f),(-.345f,.180f,.190f),(-.255f,.171f,.175f),
            (-.141f,.168f,.148f),(-.015f,.155f,.134f),(.106f,.161f,.139f),
            (.233f,.151f,.121f),(.365f,.146f,.108f),(.477f,.131f,.097f),
            (.554f,.122f,.084f),(.626f,.096f,.058f),(.679f,.029f,.015f)
        };
        const int cols=13;
        var verts=new List<Vector3>(ribs.Length*cols);
        var uv=new List<Vector2>(ribs.Length*cols);
        var front=new List<int>();
        var hem=new List<int>();
        for(int i=0;i<ribs.Length;i++) {
            var (x,half,h)=ribs[i];
            for(int j=0;j<cols;j++) {
                float t=j/(float)(cols-1)*2f-1f;
                float weight=Mathf.Pow(Mathf.Max(0f,1f-t*t),1.35f);
                float fold=Mathf.Sin(i*.94f+t*12.1f)*.005f+Mathf.Sin(i*1.71f-t*6.2f)*.004f;
                float side=t*half + .011f*Mathf.Sin(i*.93f)*(1f-.4f*weight);
                float y=.003f + h*weight + fold*Mathf.Sin(j*Mathf.PI/(cols-1));
                verts.Add(new Vector3(x,Mathf.Max(.002f,y),side));
                uv.Add(new Vector2(i/(float)(ribs.Length-1),j/(float)(cols-1)));
            }
        }
        for(int i=0;i<ribs.Length-1;i++) for(int j=0;j<cols-1;j++) {
            int a=i*cols+j,b=(i+1)*cols+j;
            var triangles=(j==0||j==cols-2)?hem:front;
            triangles.AddRange(new[]{a,a+1,b,a+1,b+1,b});
        }
        var mesh=new Mesh { name="Lona continua corrugada",subMeshCount=2 };
        mesh.SetVertices(verts);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(front,0);
        mesh.SetTriangles(hem,1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        owned.Add(mesh);
        rest.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var render=rest.gameObject.AddComponent<MeshRenderer>();
        render.sharedMaterials=new[]{canvas,seam};
        render.shadowCastingMode=ShadowCastingMode.Off;
    }

    Material Make(Shader shader, Color color,float metal,float rough) {
        var m = new Material(shader) { name="Metal del refugio",enableInstancing=true };
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Metallic",metal);
        m.SetFloat("_Smoothness",1-rough);
        owned.Add(m);
        return m;
    }
    void OnDestroy() {
        foreach(var m in owned) {
            if (!m) continue;
            if (Application.isPlaying) Destroy(m);
            else DestroyImmediate(m);
        }
    }

    static GameObject Plate(Transform group,string name,Vector3 center,Vector3 size,Material mat, bool solid) {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(group,false);
        part.transform.localPosition = center;
        part.transform.localScale = size;
        var r = part.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (!solid) {
            r.shadowCastingMode = ShadowCastingMode.Off;
            var c = part.GetComponent<BoxCollider>();
            c.enabled = false;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
        return part;
    }

    static void BuildUnit(Transform box, Material shell, Material rib, Material inside, Material handles) {
        Plate(box,"Techo abollado",new Vector3(0,1.26f,0),new Vector3(1.7f,.18f,1.36f),shell,true);
        Plate(box,"Fondo oxidado",new Vector3(0,.61f,-.632f),new Vector3(1.59f,1.22f,.075f),inside,true);
        foreach(var side in new[]{-1,1}) {
            Plate(box,"Placa lateral",new Vector3(.78f*side,.61f,0),new Vector3(.11f,1.22f,1.33f),shell,true);
            for(int i=0;i<5;i++)
                Plate(box,"Nervio",new Vector3(.841f*side,.62f,-.49f+.214f*i),new Vector3(.08f,1.17f,.097f),rib,false);
            Plate(box,"Esquina reforzada",new Vector3(.779f*side,.63f,.652f),new Vector3(.145f,1.26f,.105f),rib,false);
            Plate(box,"Marca de entrada",new Vector3(.779f*side,1.197f,.716f),new Vector3(.102f,.08f,.022f),handles,false);
        }
        Plate(box,"Umbral",new Vector3(0,.018f,.58f),new Vector3(1.53f,.034f,.19f),rib,false);
        var torn = Plate(box,"Pestillo arrancado",new Vector3(.65f,1.15f,.58f),new Vector3(.31f,.084f,.063f),handles,false);
        torn.transform.localRotation=Quaternion.Euler(0,18f,28f);
        var pocket = new GameObject("Interior para agacharse");
        pocket.transform.SetParent(box,false);
        pocket.transform.localPosition = new Vector3(0,.55f,-.16f);
        var trigger = pocket.AddComponent<BoxCollider>();
        trigger.size = new Vector3(1.24f,1.10f,.94f);
        trigger.isTrigger = true;
        var hide = pocket.AddComponent<HidingSpot>();
        hide.needsCrouch=true;
        hide.label="dentro del contenedor";
    }
}
}
