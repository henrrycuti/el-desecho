using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class Lab03Sluice : MonoBehaviour {
    public const string RootName = "LAB03 · compuerta entreabierta";
    public const string LeafName = "Hoja industrial girada";
    public const string RecessName = "Interior visible tras la rendija";
    readonly List<Object> owned=new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ObserveLab() {
        SceneManager.sceneLoaded-=OnLabLoaded;
        SceneManager.sceneLoaded+=OnLabLoaded;
    }

    static void OnLabLoaded(Scene scene,LoadSceneMode mode)=>InstallInterior(scene);

    public static Transform InstallInterior(Scene scene) {
        if(scene.name!="C1_Laboratorio" || !scene.isLoaded)return null;
        var sequence=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Chapter1Sequence>(true)).FirstOrDefault();
        if(!sequence || !sequence.entranceDoor)return null;
        var oldHinge=sequence.entranceDoor;
        var host=oldHinge.parent;
        if(!host)return null;
        if(oldHinge.name==LeafName && host.name==RootName)return host;
        if(host.name!="Puerta de la alcantarilla")return null;
        var previous=host.Find(RootName);
        if(previous)return previous;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader)return null;
        var go=new GameObject(RootName);
        go.transform.SetParent(host,false);
        // The same frame, viewed from the opposite side of the transition.
        go.transform.localRotation=Quaternion.Euler(0,180f,0);
        var kit=go.AddComponent<Lab03Sluice>();
        kit.Build(shader,null,interior:true); kit.OpenInteriorSightline(scene,shader);
        var leaf=go.transform.Find(LeafName);
        var originalUse=oldHinge.GetComponentInChildren<Interactable>(true);
        foreach(var r in oldHinge.GetComponentsInChildren<Renderer>(true))r.enabled=false;
        if(host.Find("Marco")?.GetComponent<Renderer>() is Renderer oldFrame)oldFrame.enabled=false;
        if(originalUse && originalUse.eventId=="volver"){
            originalUse.transform.SetParent(leaf,false);
            originalUse.transform.localPosition=new Vector3(1.03f,1.135f,0);
            originalUse.transform.localRotation=Quaternion.identity;
            originalUse.transform.localScale=new Vector3(2.06f,2.265f,.146f);
        }
        sequence.entranceDoor=leaf;
        return go.transform;
    }

    void OpenInteriorSightline(Scene scene,Shader shader) {
        // Only the wall modules on the south face of the lab entrance overlap this frame.
        var cell=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t=>t.name=="Sala E 8,9");
        if(!cell)return;
        const float halfAperture=1.12f, top=2.60f;
        Material wallMat=null;
        foreach(Transform part in cell) {
            if(part.name!="Panel blanco" && part.name!="Franja azul" && part.name!="Zocalo")continue;
            var old=part.GetComponent<MeshRenderer>();
            if(!old)continue;
            var b=old.bounds;
            var center=transform.InverseTransformPoint(b.center);
            if(Mathf.Abs(center.x)>.05f || Mathf.Abs(center.z-.15f)>.32f || b.size.x<3.8f || b.size.z>.45f)continue;
            float half=b.size.x*.5f, sideWidth=half-halfAperture;
            bool solid=part.name=="Panel blanco";
            var split=new StreetCinematic.Batch();
            foreach(float sign in new[]{-1f,1f}){
                var at=new Vector3(sign*(halfAperture+sideWidth*.5f),center.y,center.z);
                var size=new Vector3(sideWidth,b.size.y,b.size.z);
                split.Box(at,size);
                if(solid)BoxCollision("Jamba interior de LAB03",at,size);
            }
            if(solid){
                wallMat=old.sharedMaterial;
                float topY=center.y+b.extents.y;
                var at=new Vector3(0,(top+topY)*.5f,center.z);
                var size=new Vector3(halfAperture*2,topY-top,b.size.z);
                split.Box(at,size);BoxCollision("Dintel interior de LAB03",at,size);
                if(part.TryGetComponent<Collider>(out var body))body.enabled=false;
            }
            Draw(transform,part.name+" ajustado al vano",split,old.sharedMaterial);
            old.enabled=false;
        }
        if(!wallMat)return;
        var recess=Surface(shader,Resources.Load<Texture2D>("Sewer/OldFactory/Oxido"),
            "LAB03 / regreso en sombra",new Color(.10f,.15f,.14f),.1f,.25f);
        var reveal=new StreetCinematic.Batch();
        foreach(float x in new[]{-1.12f,1.12f})
            reveal.Box(new Vector3(x,1.26f,.91f),new Vector3(.16f,2.52f,1.52f));
        reveal.Box(new Vector3(0,-.055f,.91f),new Vector3(2.34f,.11f,1.52f));
        reveal.Box(new Vector3(0,2.57f,.91f),new Vector3(2.34f,.16f,1.52f));
        reveal.Box(new Vector3(0,1.25f,1.72f),new Vector3(2.34f,2.58f,.10f));
        Draw(transform,"Pasadizo visible detrás de LAB03",reveal,recess);
        BoxCollision("Límite hacia la alcantarilla",new Vector3(0,1.25f,1.72f),new Vector3(2.34f,2.58f,.10f));
    }

    internal static void Install(Scene scene) {
        if(scene.name!="P1_Alcantarilla" || !scene.isLoaded) return;
        var roots=scene.GetRootGameObjects();
        var door=roots.SelectMany(g=>g.GetComponentsInChildren<Interactable>(true))
            .FirstOrDefault(x=>x.eventId=="puerta-laboratorio");
        if(!door || !door.transform.parent || door.transform.parent.Find(RootName)) return;
        var t=door.transform;
        var cell=roots.Select(g=>g.transform.Find("Tuneles/Celda 13,9")).FirstOrDefault(p=>p);
        var terminal=cell?.Cast<Transform>().FirstOrDefault(p=>{
            if(p.name!="Muro") return false;
            var position=t.InverseTransformPoint(p.position);
            return Mathf.Abs(position.x)<.05f && Mathf.Abs(position.z+.30f)<.065f;
        });
        var originalWall=terminal ? terminal.GetComponent<Renderer>() : null;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader || !originalWall || !originalWall.sharedMaterial) return;

        var go=new GameObject(RootName);
        go.transform.SetParent(t.parent,false);
        go.transform.SetPositionAndRotation(t.position,t.rotation);
        var kit=go.AddComponent<Lab03Sluice>();
        kit.Build(shader,originalWall.sharedMaterial);

        kit.ClearTerminalCap(cell.Find("sewer-end"),t);
        if(terminal.TryGetComponent<Collider>(out var obstruction))
            kit.OpenTerminalCollider(obstruction);

        originalWall.enabled=false;
        foreach(Transform trim in cell) {
            if(trim.name!="Linea de mugre") continue;
            var p=t.InverseTransformPoint(trim.position);
            if(Mathf.Abs(p.x)<.05f && Mathf.Abs(p.z)<.04f && trim.TryGetComponent<Renderer>(out var obsolete))
                obsolete.enabled=false;
        }
        foreach(var name in new[]{"Marco","Hoja de la puerta","Rendija oscura"})
            if(t.Find(name)?.GetComponent<Renderer>() is Renderer old) old.enabled=false;
    }

    // Only the LAB03 end piece has a cap where a working doorway is authored.
    // Keep the tunnel shell (floor, arch and side returns) and the masonry around the opening.
    void ClearTerminalCap(Transform shell, Transform portal) {
        if (!shell) return;
        foreach (var filter in shell.GetComponentsInChildren<MeshFilter>(true)) {
            var mesh=filter.sharedMesh;
            if (!mesh || !mesh.isReadable) continue;
            var positions=mesh.vertices;
            var intoPortal=portal.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            for (int i=0;i<positions.Length;i++) positions[i]=intoPortal.MultiplyPoint3x4(positions[i]);
            Mesh opened=null;
            for (int s=0;s<mesh.subMeshCount;s++) {
                if (mesh.GetTopology(s)!=MeshTopology.Triangles) continue;
                var tris=mesh.GetTriangles(s);
                var keep=new List<int>(tris.Length);
                for(int i=0;i<tris.Length;i+=3) {
                    var a=positions[tris[i]];
                    var b=positions[tris[i+1]];
                    var c=positions[tris[i+2]];
                    var n=Vector3.Cross(b-a,c-a);
                    float front=Mathf.Max(a.z,Mathf.Max(b.z,c.z));
                    float back=Mathf.Min(a.z,Mathf.Min(b.z,c.z));
                    bool cap=front<.58f && back>-.95f && Mathf.Abs(n.z)>.72f*n.magnitude;
                    if(cap) continue;
                    keep.Add(tris[i]);keep.Add(tris[i+1]);keep.Add(tris[i+2]);
                }
                if(keep.Count==tris.Length) continue;
                if(!opened) opened=Hold(Instantiate(mesh));
                opened.SetTriangles(keep,s,false);
            }
            if(opened) filter.sharedMesh=opened;
        }
    }

    void OpenTerminalCollider(Collider blocker) {
        // The portal trigger still owns the transition. Only the solid wall in its aperture is cut.
        blocker.enabled=false;
        BoxCollision("Jamba izquierda",new Vector3(-2.11f,1.8f,-.30f),new Vector3(1.78f,3.60f,.60f));
        BoxCollision("Jamba derecha",new Vector3(2.11f,1.8f,-.30f),new Vector3(1.78f,3.60f,.60f));
        BoxCollision("Dintel",new Vector3(0,3.19f,-.30f),new Vector3(2.48f,.82f,.60f));
        // Stop before the end of the decorative recess if the player does not interact.
        BoxCollision("Límite posterior del rellano",new Vector3(0,1.285f,-1.68f),new Vector3(2.48f,2.57f,.14f));
    }

    void BoxCollision(string name,Vector3 center,Vector3 size) {
        var g=new GameObject(name);
        g.transform.SetParent(transform,false);
        g.transform.localPosition=center;
        g.AddComponent<BoxCollider>().size=size;
    }

    void Build(Shader shader,Material brick,bool interior=false) {
        Texture2D oxide=Resources.Load<Texture2D>("Sewer/OldFactory/Oxido");
        Texture2D metal=Resources.Load<Texture2D>("Sewer/OldFactory/Metal");
        var iron=Surface(shader,oxide,"Lab03 / acero oxidado",new Color(.40f,.43f,.39f),.22f,.43f);
        var plate=Surface(shader,metal,"Lab03 / hoja de acero verde",new Color(.30f,.43f,.40f),.26f,.40f);
        var rib=Surface(shader,oxide,"Lab03 / canto y refuerzos",new Color(.54f,.56f,.47f),.27f,.35f);
        var hardware=Surface(shader,metal,"Lab03 / mecanismo",new Color(.36f,.42f,.41f),.35f,.48f);
        var danger=Surface(shader,null,"Lab03 / pintura industrial",new Color(.64f,.463f,.16f),.06f,.30f);
        var depths=Surface(shader,oxide,"Lab03 / paredes interiores",new Color(.12f,.17f,.164f),0,.20f);
        var edge=Surface(shader,metal,"Lab03 / borde de vano húmedo",new Color(.185f,.25f,.23f),.25f,.47f);

        // Wall infill preserves the previous 6 m x 3.6 m terminal silhouette around the opening.
        var wall=new StreetCinematic.Batch();
        wall.Box(new Vector3(-2.11f,1.8f,-.30f),new Vector3(1.78f,3.60f,.60f));
        wall.Box(new Vector3(2.11f,1.8f,-.30f),new Vector3(1.78f,3.60f,.60f));
        wall.Box(new Vector3(0,3.19f,-.30f),new Vector3(2.48f,.82f,.60f));
        if(!interior)Draw(transform,"Mampostería alrededor del vano",wall,brick);

        var frame=new StreetCinematic.Batch();
        foreach(float x in new[]{-1.19f,1.19f})
            frame.Box(new Vector3(x,1.36f,.045f),new Vector3(.228f,2.64f,.46f));
        frame.Box(new Vector3(0,2.655f,.055f),new Vector3(2.62f,.24f,.52f));
        frame.Box(new Vector3(0,.083f,.077f),new Vector3(2.48f,.165f,.54f));
        Draw(transform,"Marco industrial con espesor",frame,iron);

        var rim=new StreetCinematic.Batch();
        foreach(float x in new[]{-1.085f,1.085f})
            rim.Box(new Vector3(x,1.36f,.097f),new Vector3(.082f,2.49f,.35f));
        rim.Box(new Vector3(0,2.53f,.109f),new Vector3(2.24f,.086f,.37f));
        rim.Box(new Vector3(0,.168f,.113f),new Vector3(2.14f,.049f,.38f));
        Draw(transform,"Junta y canto del marco",rim,edge);

        var hinge=new GameObject(LeafName).transform;
        hinge.SetParent(transform,false);
        hinge.localPosition=new Vector3(-1.015f,.204f,.207f);
        hinge.localRotation=Quaternion.Euler(0,36f,0); // open towards the dark recess, away from the player
        var skin=new StreetCinematic.Batch();
        skin.Box(new Vector3(1.03f,1.136f,0),new Vector3(2.06f,2.265f,.136f));
        skin.Box(new Vector3(1.03f,1.075f,.080f),new Vector3(1.76f,1.55f,.045f));
        Draw(hinge,"Plancha con frente y reverso",skin,plate);

        var ribs=new StreetCinematic.Batch();
        foreach(float x in new[]{.063f,1.997f})
            ribs.Box(new Vector3(x,1.132f,.006f),new Vector3(.126f,2.26f,.195f));
        foreach(float y in new[]{.070f,2.198f})
            ribs.Box(new Vector3(1.03f,y,.004f),new Vector3(1.93f,.14f,.17f));
        foreach(float y in new[]{.40f,1.03f,1.70f})
            ribs.Box(new Vector3(1.06f,y,.113f),new Vector3(1.69f,.072f,.080f));
        Draw(hinge,"Nervaduras y cantos",ribs,rib);

        var hinges=new StreetCinematic.Batch();
        foreach(float y in new[]{.43f,1.22f,2.07f}) {
            hinges.Box(new Vector3(-1.10f,y+.204f,.302f),new Vector3(.274f,.18f,.062f));
            hinges.Pipe(new[]{new Vector3(-1.015f,y+.067f,.207f),new Vector3(-1.015f,y+.34f,.207f)},
                new[]{.081f,.081f},10);
            hinges.Pipe(new[]{new Vector3(-1.015f,y+.337f,.207f),new Vector3(-1.015f,y+.367f,.207f)},
                new[]{.095f,.082f},8);
        }
        foreach(float x in new[]{-1.227f,1.227f})
            foreach(float y in new[]{.30f,.72f,1.35f,2.025f,2.415f})
                hinges.Pipe(new[]{new Vector3(x,y,.275f),new Vector3(x,y,.305f)},new[]{.028f,.025f},6);
        Draw(transform,"Tres bisagras y pernos del marco",hinges,hardware);

        var lockwork=new StreetCinematic.Batch();
        lockwork.Box(new Vector3(1.805f,1.16f,.102f),new Vector3(.271f,.325f,.090f));
        lockwork.Box(new Vector3(1.983f,1.16f,.087f),new Vector3(.235f,.114f,.126f));
        lockwork.Pipe(new[]{new Vector3(1.79f,1.12f,.153f),new Vector3(1.91f,1.12f,.225f),
            new Vector3(1.91f,1.29f,.225f),new Vector3(1.79f,1.29f,.153f)},new[]{.026f,.03f,.03f,.026f},8);
        foreach(float x in new[]{.101f,1.957f})
            foreach(float y in new[]{.224f,.64f,1.42f,2.04f})
                lockwork.Pipe(new[]{new Vector3(x,y,.109f),new Vector3(x,y,.129f)},new[]{.023f,.019f},6);
        Draw(hinge,"Pestillo macizo y tirador",lockwork,hardware);

        var hazard=new StreetCinematic.Batch();
        foreach(float y in new[]{.955f,1.068f,1.181f,1.294f})
            hazard.Box(new Vector3(1.225f,y,.282f),new Vector3(.151f,.044f,.009f),Quaternion.Euler(0,0,28f));
        Draw(transform,"Pintura de seguridad gastada",hazard,danger);

        if(interior){
            var back=new StreetCinematic.Batch();
            foreach(float y in new[]{.43f,1.09f,1.68f})
                back.Box(new Vector3(1.03f,y,-.089f),new Vector3(1.80f,.078f,.07f));
            back.Box(new Vector3(1.805f,1.16f,-.112f),new Vector3(.271f,.325f,.090f));
            back.Pipe(new[]{new Vector3(1.79f,1.12f,-.154f),new Vector3(1.91f,1.12f,-.225f),
                new Vector3(1.91f,1.29f,-.225f),new Vector3(1.79f,1.29f,-.154f)},new[]{.026f,.03f,.03f,.026f},8);
            Draw(hinge,"Refuerzos y tirador del reverso",back,hardware);
            return;
        }

        var recess=new GameObject(RecessName).transform; recess.SetParent(transform,false);
        var tunnel=new StreetCinematic.Batch();
        // Short wall just behind the leaf looked like a brick-filled doorway.
        // Give the reveals actual depth and let the corridor turn to the right.
        tunnel.Box(new Vector3(0,.073f,-3.28f),new Vector3(2.65f,.16f,6.36f));
        tunnel.Box(new Vector3(0,2.55f,-3.28f),new Vector3(2.65f,.20f,6.36f));
        tunnel.Box(new Vector3(-1.24f,1.29f,-3.28f),new Vector3(.24f,2.55f,6.36f));
        tunnel.Box(new Vector3(1.24f,1.29f,-2.08f),new Vector3(.24f,2.55f,3.95f));
        tunnel.Box(new Vector3(1.45f,1.29f,-6.42f),new Vector3(5.48f,2.55f,.16f));
        tunnel.Box(new Vector3(2.66f,.073f,-5.23f),new Vector3(3.23f,.16f,2.34f));
        tunnel.Box(new Vector3(2.66f,2.55f,-5.23f),new Vector3(3.23f,.20f,2.34f));
        tunnel.Box(new Vector3(2.66f,1.29f,-4.08f),new Vector3(3.23f,2.55f,.16f));
        tunnel.Box(new Vector3(4.19f,1.29f,-5.23f),new Vector3(.18f,2.55f,2.34f));
        Draw(recess,"Pasadizo industrial al fondo",tunnel,depths);

        var services=new StreetCinematic.Batch();
        services.Pipe(new[]{new Vector3(-1.09f,2.28f,-.27f),new Vector3(-1.09f,2.28f,-5.92f),
            new Vector3(-.90f,2.28f,-6.18f),new Vector3(1.9f,2.28f,-6.18f)},new[]{.039f,.039f,.039f,.039f},8);
        for(int i=1;i<6;i++)
            services.Box(new Vector3(.77f,.162f,-i*.87f),new Vector3(.29f,.017f,.055f));
        Draw(recess,"Guia de cables y placas hacia el laboratorio",services,edge);
        var soft=new GameObject("Luz pasillo LAB03"); soft.transform.SetParent(recess,false);
        soft.transform.localPosition=new Vector3(.63f,2.16f,-5.21f);
        var light=soft.AddComponent<Light>();
        light.type=LightType.Point; light.color=new Color(.58f,.75f,.80f);
        light.intensity=1.30f; light.range=4.6f; light.shadows=LightShadows.None;
    }

    Material Surface(Shader shader,Texture2D texture,string title,Color color,float metallic,float smooth) {
        var m=Hold(new Material(shader){name=title});
        if(texture) m.SetTexture("_BaseMap",texture);
        m.SetColor("_BaseColor",color); m.SetFloat("_Metallic",metallic); m.SetFloat("_Smoothness",smooth);
        return m;
    }
    void Draw(Transform parent,string name,StreetCinematic.Batch batch,Material material) {
        var g=new GameObject(name); g.transform.SetParent(parent,false);
        g.AddComponent<MeshFilter>().sharedMesh=Hold(batch.Make());
        var r=g.AddComponent<MeshRenderer>(); r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    }
    T Hold<T>(T item) where T:Object { owned.Add(item); return item; }
    void OnDestroy() {
        foreach(var o in owned)
            if(o) { if(Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
    }
}
}
