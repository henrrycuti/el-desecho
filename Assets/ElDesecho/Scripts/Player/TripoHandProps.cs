using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
// Short-lived hand props are visual only; the world interaction remains authoritative.
public sealed class TripoHandProps : MonoBehaviour {
    readonly Dictionary<string,GameObject> models=new();
    readonly List<Material> owned=new();
    public void Show(Transform anchor,string item) {
        foreach(var value in models.Values) value.SetActive(false);
        if(!anchor || string.IsNullOrEmpty(item))return;
        if(models.TryGetValue(item,out var cached)){cached.SetActive(true);return;}
        var root=new GameObject("Objeto en mano izquierda: "+item);
        root.transform.SetParent(anchor,false);
        models.Add(item,root);
        if(item=="piedra") StoneVisual.Attach(root.transform,1,.059f,false);
        else if(item=="adrenalina") Model(root.transform,"Props/Adrenaline/MedicalSyringe",.118f);
        else if(item=="antidoto") Model(root.transform,"Props/Antidote/GlassBottle",.090f);
        else if(item=="pila"){
            var amber=Mat(new Color(.72f,.40f,.13f));var cap=Mat(new Color(.64f,.67f,.65f));
            Part(root.transform,PrimitiveType.Cylinder,Vector3.zero,new Vector3(.018f,.028f,.018f),amber);
            Part(root.transform,PrimitiveType.Cylinder,Vector3.up*.031f,new Vector3(.011f,.004f,.011f),cap);
        }else if(item=="llave"){
            var metal=Mat(new Color(.62f,.57f,.42f));
            Part(root.transform,PrimitiveType.Cube,new Vector3(0,-.008f,.01f),new Vector3(.010f,.042f,.0035f),metal);
            Part(root.transform,PrimitiveType.Cylinder,new Vector3(0,.020f,.01f),new Vector3(.023f,.003f,.022f),metal).localRotation=Quaternion.Euler(90,0,0);
            Part(root.transform,PrimitiveType.Cube,new Vector3(.008f,-.024f,.01f),new Vector3(.012f,.007f,.0035f),metal);
        }else if(item=="gafas"){
            var frame=Mat(new Color(.15f,.18f,.16f));var optics=Mat(new Color(.13f,.59f,.28f));
            root.transform.localRotation=Quaternion.Euler(-12,0,78);
            Part(root.transform,PrimitiveType.Cube,Vector3.zero,new Vector3(.095f,.034f,.029f),frame);
            for(int i=-1;i<=1;i+=2){
                var lens=Part(root.transform,PrimitiveType.Cylinder,new Vector3(.029f*i,0,.023f),new Vector3(.026f,.010f,.026f),optics);
                lens.localRotation=Quaternion.Euler(90,0,0);
            }
        }
        foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.renderingLayerMask=1u<<7;
        }
        foreach(var hit in root.GetComponentsInChildren<Collider>(true))hit.enabled=false;
    }

    void Model(Transform root,string path,float size){
        var source=Resources.Load<GameObject>(path);if(!source)return;
        var art=Instantiate(source,root,false);
        var r=art.GetComponentsInChildren<Renderer>();if(r.Length==0)return;
        var b=r[0].bounds;foreach(var x in r)b.Encapsulate(x.bounds);
        float d=Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));
        if(d<.0001f)return;
        float f=size/d;var c=root.InverseTransformPoint(b.center);
        art.transform.localScale*=f;art.transform.localPosition=(art.transform.localPosition-c)*f;
    }
    Material Mat(Color c){
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor",c);m.SetColor("_EmissionColor",c*.19f);m.EnableKeyword("_EMISSION");
        owned.Add(m);return m;
    }
    static Transform Part(Transform root,PrimitiveType type,Vector3 pos,Vector3 scale,Material mat){
        var go=GameObject.CreatePrimitive(type);
        go.transform.SetParent(root,false);go.transform.localPosition=pos;go.transform.localScale=scale;
        go.GetComponent<MeshRenderer>().sharedMaterial=mat;
        return go.transform;
    }
    void OnDestroy(){foreach(var m in owned)if(m) {if(Application.isPlaying)Destroy(m);else DestroyImmediate(m);}}
}
}
