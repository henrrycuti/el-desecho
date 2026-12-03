using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public static class LabExtraMaskedScientists {
    public const string GroupName="Cientificos adicionales con traje blanco";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded; }
    static void Loaded(Scene scene,LoadSceneMode mode) { Install(scene); }

    public static Transform Install(Scene scene) {
        if(!scene.isLoaded || scene.name!="C1_Laboratorio") return null;
        var root=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="C1_Laboratorio");
        if(!root) return null;
        var prior=root.transform.Find(GroupName);
        if(prior)return prior;
        var reserved=root.GetComponentsInChildren<Transform>(true).Where(t=>{
            string name=t.name.ToLowerInvariant();
            return name.Contains("cientifico")||name.Contains("cadaver")||name.Contains("manta")||
                name.Contains("sabana")||name.Contains("fotografiar");
        }).Select(t=>t.position).ToArray();
        var group=new GameObject(GroupName).transform;group.SetParent(root.transform,false);
        var points=new[]{
            (new Vector3(37.1f,0,-23.0f),-13f),
            (new Vector3(42.9f,0,-26.6f),25f),
            (new Vector3(28.9f,0,-21.3f),-11f),
            (new Vector3(34.6f,0,-28.6f),89f),
            (new Vector3(38.9f,0,-19.5f),92f),
            (new Vector3(34.8f,0,-17.8f),82f),
            (new Vector3(41.2f,0,-20.8f),15f),
            (new Vector3(36.7f,0,-27.1f),90f)
        };
        Physics.SyncTransforms();
        foreach(var candidate in points) {
            var point=candidate.Item1;
            if(reserved.Any(p=>FlatDistance(p,point)<1.5f) ||
               group.Cast<Transform>().Any(t=>FlatDistance(t.position,point)<3f)) continue;
            var heading=Quaternion.Euler(0,candidate.Item2,0);
            if(Physics.OverlapBox(point+Vector3.up*.29f,new Vector3(.40f,.21f,.93f),
                   heading,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).Length!=0) continue;
            var floor=Physics.RaycastAll(point+Vector3.up*.35f,Vector3.down,.56f,
                   Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                .Where(h=>h.normal.y>.7f&&Mathf.Abs(h.point.y-point.y)<.06f).OrderBy(h=>h.distance).FirstOrDefault();
            if(!floor.collider) continue;
            WhiteMaskedScientist.Place(group,floor.point,candidate.Item2,group.childCount%2!=0);
            if(group.childCount>=3)break;
        }
        return group;
    }

    static float FlatDistance(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;
}
}
