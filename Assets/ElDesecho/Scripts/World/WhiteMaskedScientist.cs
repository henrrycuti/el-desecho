using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
// Additional dressing only: the authored bodies and blankets remain independent.
public sealed class WhiteMaskedScientist : MonoBehaviour {
    public const string ResourceRoot="Lab/ScientistCasualties/";
    Material suit;

    public static Transform Place(Transform parent,Vector3 floorWorld,float yaw,bool sidePose) {
        if(!parent) return null;
        var key=sidePose?"ScientistCostado":"ScientistSupino";
        var model=Resources.Load<GameObject>(ResourceRoot+key);
        var texture=Resources.Load<Texture2D>(ResourceRoot+"Scientist_Albedo");
        var lit=Shader.Find("Universal Render Pipeline/Lit");
        if(!model || !texture || !lit) return null;

        if(!parent.TryGetComponent<WhiteMaskedScientist>(out var cache))
            cache=parent.gameObject.AddComponent<WhiteMaskedScientist>();
        if(!cache.suit) {
            cache.suit=new Material(lit){name="Traje blanco y mascarilla LAB03"};
            cache.suit.SetTexture("_BaseMap",texture);
            cache.suit.SetColor("_BaseColor",Color.white);
            cache.suit.SetFloat("_Smoothness",.26f);
        }

        var anchor=new GameObject("Cientifico caido con mascarilla").transform;
        anchor.SetParent(parent,false);
        anchor.SetPositionAndRotation(floorWorld,Quaternion.Euler(0,yaw,0));
        var copy=Instantiate(model,anchor,false).transform;
        // Decoration only, even if a future import adds a collider.
        foreach(var collider in copy.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
        var renders=copy.GetComponentsInChildren<MeshRenderer>(true);
        if(renders.Length==0) { Free(anchor.gameObject);return null; }
        var bounds=new Bounds();bool first=true;
        foreach(var renderer in renders) {
            var local=renderer.localBounds;
            var basis=anchor.worldToLocalMatrix*renderer.localToWorldMatrix;
            for(int corner=0;corner<8;corner++) {
                var e=local.extents;
                var p=local.center+new Vector3((corner&1)==0?-e.x:e.x,
                    (corner&2)==0?-e.y:e.y,(corner&4)==0?-e.z:e.z);
                p=basis.MultiplyPoint3x4(p);
                if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);
            }
            var materials=renderer.sharedMaterials.Select(_=>cache.suit).ToArray();
            renderer.sharedMaterials=materials;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        // Authored export is Z-long and Y-up. Ground contact comes from the posed mesh bounds.
        float desired=sidePose?1.58f:1.70f;
        float scale=desired/Mathf.Max(.01f,bounds.size.z);
        copy.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        anchor.localScale*=scale;
        anchor.position+=Vector3.up*.012f;
        return anchor;
    }

    void OnDestroy() => Free(suit);
    static void Free(Object obj) {
        if(!obj)return;
        if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj);
    }
}
}
