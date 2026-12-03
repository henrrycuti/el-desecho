using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
public sealed partial class LabEquipmentSet {
    const string WreckageName="Equipos caidos de LAB03";
    Material brokenGlass, brokenPlastic;
    Mesh fragments;

    void BuildWreckage(Transform lab) {
        var floor=lab.Find("Laboratorio");
        if(!floor) return;
        var wreckage=new GameObject(WreckageName).transform;
        wreckage.SetParent(transform,false);
        brokenGlass=Surface("Vidrio quebrado apagado",new Color(.26f,.36f,.40f),.72f,.13f);
        brokenPlastic=Surface("Fragmentos oscuros de carcasa",new Color(.17f,.18f,.17f),.25f,.04f);
        fragments=MakeFragments();
        AddCluster(floor,wreckage,"Sala H 10,4",new Vector2(-.69f,1.12f),158f,true);
        AddCluster(floor,wreckage,"Sala H 8,7",new Vector2(-.96f,-.66f),-31f,true);
        AddCluster(floor,wreckage,"Sala H 8,4",new Vector2(-1.02f,.65f),21f,false);
    }

    void AddCluster(Transform lab,Transform wreckage,string room,Vector2 offset,float yaw,bool computer) {
        var tile=lab.Find(room)?.Find("Suelo de azulejos");
        if(!tile || !tile.TryGetComponent<Renderer>(out var floor)) return;
        var b=floor.bounds;
        var pile=new GameObject(computer?"Puesto CRT derribado":"Microscopio derribado").transform;
        pile.SetParent(wreckage,false);
        pile.SetPositionAndRotation(new Vector3(b.center.x+offset.x,b.max.y,b.center.z+offset.y),
                                    Quaternion.Euler(0,yaw,0));
        if(computer) {
            // Screen removed; the screen casing and the loose keyboard are separated by the impact.
            PlaceWreck(pile,"Monitor volcado sin cristal",Vector3.zero,new Vector3(-10,0,104),
                new[]{"CRT_Monitor"});
            PlaceWreck(pile,"Gabinete desplazado",new Vector3(.57f,0,-.29f),new Vector3(0,-31,11),
                new[]{"CRT_Caja","CRT_Frente"});
            PlaceWreck(pile,"Teclado desprendido",new Vector3(-.34f,0,-.25f),new Vector3(0,41,166),
                new[]{"CRT_Teclado"});
        } else {
            PlaceWreck(pile,"Microscopio caido de lado",Vector3.zero,new Vector3(6,0,86),
                new[]{"Microscopio_Cuerpo"});
        }
        var broken=new GameObject(computer?"Cristales de pantalla":"Laminillas partidas");
        broken.transform.SetParent(pile,false);
        broken.transform.localPosition=computer ? new Vector3(-.17f,.003f,-.30f):new Vector3(.14f,.003f,-.23f);
        broken.transform.localScale=computer ? Vector3.one:Vector3.one*.58f;
        broken.AddComponent<MeshFilter>().sharedMesh=fragments;
        var r=broken.AddComponent<MeshRenderer>();
        r.sharedMaterials=new[]{brokenGlass,brokenPlastic};
        r.shadowCastingMode=ShadowCastingMode.Off;
    }

    void PlaceWreck(Transform pile,string title,Vector3 offset,Vector3 angles,string[] meshes) {
        var item=Model(pile,title,offset,0,meshes);
        item.localRotation=Quaternion.Euler(angles);
        float bottom=WreckBottom(item);
        if(float.IsInfinity(bottom)) return;
        item.position+=Vector3.up*(pile.position.y-bottom+.002f);
        foreach(var r in item.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode=ShadowCastingMode.On;
    }

    static float WreckBottom(Transform item) {
        float bottom=float.PositiveInfinity;
        foreach(var f in item.GetComponentsInChildren<MeshFilter>()) {
            var mesh=f.sharedMesh;
            if(!mesh) continue;
            if(mesh.isReadable) {
                // Use actual rotated vertices: a tall empty corner of an AABB cannot support a prop.
                foreach(var v in mesh.vertices) bottom=Mathf.Min(bottom,f.transform.TransformPoint(v).y);
            } else {
                var b=mesh.bounds;
                for(int i=0;i<8;i++) {
                    var v=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    bottom=Mathf.Min(bottom,f.transform.TransformPoint(v).y);
                }
            }
        }
        return bottom;
    }

    static Mesh MakeFragments() {
        var rng=new System.Random(713);
        var verts=new Vector3[33];
        var glass=new int[48];
        var plastic=new int[18];
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        for(int i=0;i<11;i++) {
            float x=Range(-.19f,.24f),z=Range(-.16f,.18f),w=Range(.013f,.063f),d=Range(.016f,.046f);
            int n=i*3;
            verts[n]=new Vector3(x,0,z);
            verts[n+1]=new Vector3(x+w,Range(.001f,.008f),z+d*.36f);
            verts[n+2]=new Vector3(x-w*.33f,0,z+d);
            var tris=i<8?glass:plastic;
            int t=(i<8?i:i-8)*6;
            tris[t]=n;tris[t+1]=n+2;tris[t+2]=n+1;
            tris[t+3]=n;tris[t+4]=n+1;tris[t+5]=n+2;
        }
        var result=new Mesh{name="Fragmentos compartidos de equipos",vertices=verts,subMeshCount=2};
        result.SetTriangles(glass,0);
        result.SetTriangles(plastic,1);
        // Upwards normals for tiny floor chips; duplicated back faces keep their silhouette at grazing angles.
        var normals=new Vector3[verts.Length];
        for(int i=0;i<normals.Length;i++) normals[i]=Vector3.up;
        result.normals=normals;
        result.RecalculateBounds();
        return result;
    }
    void ReleaseWreckage() {
        Release(brokenGlass);Release(brokenPlastic);
        if(fragments) { if(Application.isPlaying) Destroy(fragments); else DestroyImmediate(fragments); }
    }
}
}
