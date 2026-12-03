
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
// Decoration only. The tunnel and ladder retain their original colliders and route.
public sealed class SewerPlantLife : MonoBehaviour {
    const string PlantPath="Sewer/PlantLife/";
    Material fungus, bark;
    Mesh rootsMesh;

    public static bool Install(Transform parent, Transform tunnels) {
        var old=parent.Find("Vegetacion del alcantarillado");
        if(old) return old.Find("Hongos escaneados");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) return false;
        var root=new GameObject("Vegetacion del alcantarillado");
        root.transform.SetParent(parent,false);
        var plants=root.AddComponent<SewerPlantLife>();
        plants.AddEntranceBranches(tunnels,shader);
        return plants.AddShelfPatches(tunnels,shader);
    }

    bool AddShelfPatches(Transform tunnels,Shader shader) {
        var scan=Resources.Load<GameObject>(PlantPath+"ShelfMushroom");
        var texture=Resources.Load<Texture2D>(PlantPath+"ShelfMushroom_Albedo");
        if(!scan || !texture) return false;
        fungus=new Material(shader) { name="Resina humeda / poliporo 46.19", enableInstancing=true };
        fungus.SetTexture("_BaseMap",texture);
        fungus.SetColor("_BaseColor",new Color(.81f,.72f,.54f));
        fungus.SetFloat("_Smoothness",.30f);

        var clusters=new GameObject("Hongos escaneados").transform;
        clusters.SetParent(transform,false);
        var patch=new[]{
            ("Celda 2,1",Vector3.back,-.53f,1.18f,.72f, 0f),
            ("Celda 3,1",Vector3.back,-.75f,1.35f,.87f, 1f),
            ("Celda 4,1",Vector3.forward,.61f,.85f,.67f, 2f),
            ("Celda 5,2",Vector3.right,.38f,1.19f,.67f, 3f)
        };
        int count=0;
        foreach(var (cellName,inward,along,y,width,variation) in patch) {
            var cell=tunnels.Find(cellName);
            if(!cell) continue;
            var side=Vector3.Cross(Vector3.up,inward);
            var center=cell.localPosition-inward*2.40f+side*along+Vector3.up*y;
            if(AddShelf(clusters,scan,center,inward,width,-4f+variation*3f,-10f+variation*4f)) count++;
            AddShelf(clusters,scan,center+side*.26f-Vector3.up*.34f,inward,width*.71f,9f-variation*4f,13f);
            AddShelf(clusters,scan,center-side*.33f-Vector3.up*.49f,inward,width*.52f,-8f,-14f);
            if(variation==1f)
                AddShelf(clusters,scan,center-side*.35f+Vector3.up*.31f,inward,width*.48f,11f,8f);
        }
        if(count==0) {
            if(Application.isPlaying) Destroy(clusters.gameObject); else DestroyImmediate(clusters.gameObject);
        }
        return count>0;
    }

    bool AddShelf(Transform clusters,GameObject scan,Vector3 surface,Vector3 inward,float width,float tilt,float yaw) {
        var wrapper=new GameObject("Poliporo de repisa").transform;
        wrapper.SetParent(clusters,false);
        var model=Instantiate(scan,wrapper,false).transform;
        var bounds=ModelBounds(wrapper);
        if(bounds.size.x<.001f || bounds.size.z<.001f || bounds.size.y<.001f) {
            wrapper.gameObject.SetActive(false);
            return false;
        }
        var face=Quaternion.LookRotation(inward,Vector3.up);
        var pose=face*Quaternion.Euler(-1f,yaw,tilt);
        wrapper.localPosition=surface-inward*.13f;
        wrapper.localRotation=pose;
        // Imported root remains untouched. Normalize by measured width and bury the rough base.
        float scale=width/bounds.size.x;
        wrapper.localScale=Vector3.one*scale;
        model.localPosition+=new Vector3(-bounds.center.x,-bounds.center.y,-bounds.min.z);
        Paint(wrapper,fungus);
        return true;
    }

    void AddEntranceBranches(Transform tunnels,Shader shader) {
        var cell=tunnels.Find("Celda 1,1");
        var tree=Resources.Load<GameObject>("Street/Industrial/DeadTree");
        if(!cell || !tree) return;
        bark=new Material(shader) { name="Raices secas junto al pozo" };
        bark.SetTexture("_BaseMap",Resources.Load<Texture2D>("Street/Industrial/Tree_DeadBark"));
        bark.SetColor("_BaseColor",new Color(.54f,.47f,.37f));
        bark.SetFloat("_Smoothness",.24f);
        var group=new GameObject("Ramas y raices de la entrada").transform;
        group.SetParent(transform,false);
        var wrapper=new GameObject("Brote seco del respiradero").transform;
        wrapper.SetParent(group,false);
        var model=Instantiate(tree,wrapper,false).transform;
        var b=ModelBounds(wrapper);
        if(b.size.y>.01f) {
            wrapper.localScale=new Vector3(.70f/b.size.y,.88f/b.size.y,Mathf.Min(.70f/b.size.y,.29f/Mathf.Max(.01f,b.size.z)));
            model.localPosition+=new Vector3(0f,-b.min.y,0f);
            wrapper.localPosition=cell.localPosition+new Vector3(1.30f,3.49f,2.346f);
            wrapper.localRotation=Quaternion.Euler(0,7,164);
            Paint(wrapper,bark);
        } else wrapper.gameObject.SetActive(false);
        var ram=new StreetCinematic.Batch();
        var corner=cell.localPosition+new Vector3(1.30f,3.55f,2.382f);
        ram.Pipe(new[]{corner,corner+new Vector3(-.28f,-.29f,-.05f),
            corner+new Vector3(-.17f,-.62f,-.06f),corner+new Vector3(-.35f,-.93f,-.04f)},
            new[]{.066f,.047f,.027f,.008f},8);
        ram.Pipe(new[]{corner,corner+new Vector3(.23f,-.21f,-.04f),
            corner+new Vector3(.42f,-.54f,-.08f),corner+new Vector3(.48f,-.78f,-.10f)},
            new[]{.058f,.041f,.021f,.006f},8);
        ram.Pipe(new[]{corner+new Vector3(.22f,-.22f,-.06f),corner+new Vector3(.39f,-.28f,-.11f),
            corner+new Vector3(.57f,-.37f,-.08f)},new[]{.033f,.021f,.005f},7);
        var roots=new GameObject("Raices que salen de la junta").transform;
        roots.SetParent(group,false);
        rootsMesh=ram.Make();
        roots.gameObject.AddComponent<MeshFilter>().sharedMesh=rootsMesh;
        roots.gameObject.AddComponent<MeshRenderer>().sharedMaterial=bark;
        Paint(roots,bark);
    }

    static void Paint(Transform target,Material mat) {
        foreach(var r in target.GetComponentsInChildren<MeshRenderer>(true)) {
            var slots=r.sharedMaterials;
            for(int i=0;i<slots.Length;i++) slots[i]=mat;
            r.sharedMaterials=slots;
            r.shadowCastingMode=ShadowCastingMode.Off;
        }
    }

    static Bounds ModelBounds(Transform root) {
        bool first=true;
        var b=new Bounds();
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
            var a=r.localBounds;
            var matrix=root.worldToLocalMatrix*r.localToWorldMatrix;
            for(int i=0;i<8;i++) {
                var p=matrix.MultiplyPoint3x4(new Vector3((i&1)==0?a.min.x:a.max.x,
                    (i&2)==0?a.min.y:a.max.y,(i&4)==0?a.min.z:a.max.z));
                if(first) { b=new Bounds(p,Vector3.zero); first=false; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    void OnDestroy() {
        foreach(var item in new Object[]{fungus,bark,rootsMesh}) {
            if(!item) continue;
            if(Application.isPlaying) Destroy(item); else DestroyImmediate(item);
        }
    }
}
}
