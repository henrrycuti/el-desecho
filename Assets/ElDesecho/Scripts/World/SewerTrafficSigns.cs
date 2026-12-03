using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
// Visual-only enamel road plates used at the closed access and inside the tunnels.
public sealed class SewerTrafficSigns : MonoBehaviour {
    public const string StreetRoot = "Señales viales · acceso";
    public const string LabSign = "Placa vial · laboratorio";
    public const string WaterSign = "Placa vial · suelo mojado";
    enum Icon { Restricted, Manhole, Wet, Laboratory }

    readonly List<Object> owned = new();
    Material steel;
    Mesh cube;

    public static void InstallStreet(Transform city) {
        if(!city || !city.parent || city.Find(StreetRoot)) return;
        var service=city.parent.Find("Entrada de mantenimiento");
        if(!service) return;
        var kit=Create(city,StreetRoot);
        if(!kit) return;
        var old=service.Find("Letrero");
        if(old && old.TryGetComponent<Renderer>(out var board)) board.enabled=false;
        foreach(var label in service.GetComponentsInChildren<TextMesh>(true)) {
            if((label.text=="SERVICIO" || label.text=="ALCANTARILLADO") &&
                label.TryGetComponent<Renderer>(out var r)) r.enabled=false;
        }
        kit.Place("Placa vial · acceso restringido",new Vector3(8.53f,1.57f,8.055f),
            Vector3.back, .49f,Icon.Restricted,false,-3f);
        kit.PlaceQuarantine();
        kit.Place("Placa vial · alcantarilla",new Vector3(8.36f,1.56f,22.36f),
            new Vector3(.29f,0,-1), .73f,Icon.Manhole,true,2f);
    }

    internal static void InstallSewer(Transform dressing,Transform cell) {
        if(!dressing || !cell || dressing.Find("Señales viales · túnel")) return;
        var kit=Create(dressing,"Señales viales · túnel");
        if(!kit) return;
        kit.Place(WaterSign,kit.transform.InverseTransformPoint(
            cell.TransformPoint(new Vector3(-1.15f,1.69f,2.355f))),Vector3.back,.65f,Icon.Wet,false,-4f);
        var label=cell.gameObject.scene.GetRootGameObjects()
            .SelectMany(x=>x.GetComponentsInChildren<TextMesh>(true))
            .FirstOrDefault(x=>x.text.StartsWith("LAB-03  ACCESO RESTRINGIDO",System.StringComparison.Ordinal));
        if(!label || !label.transform.parent) return;
        var parent=label.transform.parent;
        kit.Place(LabSign,kit.transform.InverseTransformPoint(parent.TransformPoint(new Vector3(.52f,2.84f,.21f))),
            kit.transform.InverseTransformDirection(parent.forward), .63f,Icon.Laboratory,false,1.7f);
        if(label.TryGetComponent<Renderer>(out var old)) old.enabled=false;
    }

    static SewerTrafficSigns Create(Transform parent,string name) {
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) return null;
        var go=new GameObject(name); go.transform.SetParent(parent,false);
        var kit=go.AddComponent<SewerTrafficSigns>();
        kit.steel=kit.Hold(new Material(shader) {name="Acero envejecido · señales"});
        kit.steel.SetColor("_BaseColor",new Color(.195f,.207f,.194f));
        kit.steel.SetFloat("_Smoothness",.32f);
        kit.steel.SetFloat("_Metallic",.22f);
        var box=new StreetCinematic.Batch(); box.Box(Vector3.zero,Vector3.one);
        kit.cube=kit.Hold(box.Make());
        return kit;
    }


    void PlaceQuarantine() {
        const string folder="Street/Quarantine/";
        var model=Resources.Load<GameObject>(folder+"PlacaCuarentena");
        var pigment=Resources.Load<Texture2D>(folder+"CuarentenaColor");
        if(!model || !pigment) return;
        var mount=new GameObject("Cartel de cuarentena (reja derecha)").transform;
        mount.SetParent(transform,false);
        mount.localPosition=new Vector3(11.68f,1.43f,8.02f);
        mount.localRotation=Quaternion.Euler(0,180f,-3f);
        var plate=Instantiate(model,mount,false);
        var enamel=Hold(new Material(steel.shader) {name="Cartel de cuarentena / esmalte original"});
        enamel.SetTexture("_BaseMap",pigment);
        enamel.SetColor("_BaseColor",new Color(.86f,.84f,.77f));
        enamel.SetFloat("_Smoothness",.28f);
        var n=Resources.Load<Texture2D>(folder+"CuarentenaNormal");
        if(n) { enamel.SetTexture("_BumpMap",n); enamel.SetFloat("_BumpScale",.67f); enamel.EnableKeyword("_NORMALMAP"); }
        enamel.SetTexture("_EmissionMap",pigment);
        enamel.SetColor("_EmissionColor",new Color(.14f,.132f,.113f));
        enamel.EnableKeyword("_EMISSION");
        foreach(var part in plate.GetComponentsInChildren<MeshRenderer>()){
            var mats=part.sharedMaterials;
            for(int i=0;i<mats.Length;i++) mats[i]=enamel;
            part.sharedMaterials=mats;
            part.shadowCastingMode=ShadowCastingMode.Off;
        }
        foreach(float x in new[]{-.17f,.17f}) {
            Renderable(mount,"Abrazadera en reja",cube,steel,new Vector3(x,-.13f,-.08f),new Vector3(.044f,.26f,.13f));
            Renderable(mount,"Tornillo de fijacion",cube,steel,new Vector3(x,-.13f,.018f),new Vector3(.026f,.026f,.022f));
        }
    }

    void Place(string name,Vector3 local,Vector3 normal,float size,Icon icon,bool post,float roll) {
        var sign=new GameObject(name).transform;
        sign.SetParent(transform,false); sign.localPosition=local;
        sign.localRotation=Quaternion.LookRotation(normal,Vector3.up)*Quaternion.Euler(0,0,roll);
        var face=Hold(new Material(steel.shader) {name=name+" / esmalte"});
        face.SetTexture("_BaseMap",Hold(Paint(icon)));
        face.SetFloat("_Smoothness",.29f);
        face.SetFloat("_Metallic",.02f);
        var shape=Hold(PlateMesh(Outline(icon)));
        var panel=Renderable(sign,"Placa metálica",shape,steel,Vector3.zero,new Vector3(size,size,1f));
        panel.GetComponent<MeshRenderer>().sharedMaterials=new[]{face,steel};
        foreach(float y in new[]{-.24f,.31f}) {
            // The yellow triangular plate narrows at its top; both bolts resolve on the centerline.
            float boltY=icon==Icon.Wet || icon==Icon.Laboratory ? y-.034f : y;
            Renderable(sign,"Remache",cube,steel,new Vector3(0,boltY*size,.014f),
                new Vector3(.025f,.025f,.018f)).localRotation=Quaternion.Euler(0,0,45);
        }
        if(post) {
            float height=local.y-.215f;
            Renderable(transform,"Poste de acero",cube,steel,
                local-Vector3.up*(height*.5f)-normal.normalized*.046f,new Vector3(.041f,height,.041f));
        } else {
            Renderable(sign,"Abrazadera",cube,steel,new Vector3(0,-.04f,-.030f),new Vector3(size*.65f,.045f,.045f));
        }
    }

    static Transform Renderable(Transform parent,string name,Mesh mesh,Material mat,Vector3 pos,Vector3 scale) {
        var go=new GameObject(name); go.transform.SetParent(parent,false);
        go.transform.localPosition=pos; go.transform.localScale=scale;
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.AddComponent<MeshRenderer>(); r.sharedMaterial=mat;
        r.shadowCastingMode=ShadowCastingMode.Off;
        return go.transform;
    }

    static Vector2[] Outline(Icon icon) {
        switch(icon) {
            case Icon.Manhole: return new[]{new Vector2(.48f,0),new Vector2(0,.48f),new Vector2(-.48f,0),new Vector2(0,-.48f)};
            case Icon.Wet:
            case Icon.Laboratory: return new[]{new Vector2(.48f,-.37f),new Vector2(0,.48f),new Vector2(-.48f,-.37f)};
            default:
                var p=new Vector2[32];
                for(int i=0;i<p.Length;i++) {
                    float a=i*2f*Mathf.PI/p.Length; p[i]=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.48f;
                }
                return p;
        }
    }

    static Mesh PlateMesh(Vector2[] points) {
        var verts=new List<Vector3>(); var uv=new List<Vector2>(); var face=new List<int>(); var side=new List<int>();
        int V(Vector2 p,float z) { int i=verts.Count; verts.Add(new Vector3(p.x,p.y,z)); uv.Add(p+Vector2.one*.5f); return i; }
        const float d=.010f;
        for(int j=0;j<points.Length;j++) {
            var a=points[j]; var b=points[(j+1)%points.Length];
            face.Add(V(Vector2.zero,d)); face.Add(V(a,d)); face.Add(V(b,d));
            side.Add(V(Vector2.zero,-d)); side.Add(V(b,-d)); side.Add(V(a,-d));
            int k=V(a,d); V(a,-d); V(b,-d); V(b,d);
            side.Add(k); side.Add(k+1); side.Add(k+2);
            side.Add(k); side.Add(k+2); side.Add(k+3);
        }
        var mesh=new Mesh {name="Lámina vial con canto"};
        mesh.SetVertices(verts); mesh.SetUVs(0,uv); mesh.subMeshCount=2;
        mesh.SetTriangles(face,0); mesh.SetTriangles(side,1);
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }

    static Texture2D Paint(Icon icon) {
        const int n=128;
        var t=new Texture2D(n,n,TextureFormat.RGBA32,true) {
            name="Esmalte y pictograma vial",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
        };
        var px=new Color32[n*n]; var rim=Outline(icon);
        var amber=new Color(.78f,.60f,.23f);
        var black=new Color(.068f,.076f,.075f);
        var zinc=new Color(.38f,.39f,.33f);
        var rust=new Color(.31f,.205f,.13f);
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
            var p=new Vector2((x+.5f)/n-.5f,(y+.5f)/n-.5f);
            float edge=float.PositiveInfinity;
            for(int k=0;k<rim.Length;k++) {
                var a=rim[k]; var q=rim[(k+1)%rim.Length]-a;
                edge=Mathf.Min(edge,(q.x*(p.y-a.y)-q.y*(p.x-a.x))/q.magnitude);
            }
            Color c=amber;
            if(icon==Icon.Restricted) {
                c=new Color(.64f,.238f,.164f);
                if (Mathf.Abs(p.y)<.064f && Mathf.Abs(p.x)<.29f) c=new Color(.79f,.775f,.66f);
                if(edge<.032f) c=zinc;
            } else {
                if(edge<.032f) c=black;
                if(icon==Icon.Manhole) {
                    var ellipse=new Vector2(p.x,p.y*1.58f);
                    if(Mathf.Abs(ellipse.magnitude-.194f)<.017f ||
                        (ellipse.magnitude<.165f && Mathf.Abs(Mathf.Repeat(p.x+.02f,.066f)-.033f)<.010f)) c=black;
                } else if(icon==Icon.Wet) {
                    var head=p-new Vector2(-.057f,.134f);
                    if(head.magnitude<.045f || Line(p,-.031f,.079f,.040f,-.056f,.023f) ||
                       Line(p,-.028f,.065f,-.155f,.023f,.017f) || Line(p,-.028f,.060f,.101f,.094f,.017f) ||
                       Line(p,.039f,-.055f,-.065f,-.126f,.022f) || Line(p,.039f,-.055f,.144f,-.082f,.022f) ||
                       Line(p,-.118f,-.214f,.183f,-.214f,.012f)) c=black;
                } else {
                    if(Line(p,-.060f,.154f,.060f,.154f,.016f) ||
                       Line(p,-.040f,.146f,-.040f,.018f,.014f) || Line(p,.040f,.146f,.040f,.018f,.014f) ||
                       Line(p,-.040f,.023f,-.140f,-.157f,.015f) || Line(p,.040f,.023f,.140f,-.157f,.015f) ||
                       (p.y>-.179f && p.y<-.074f && Mathf.Abs(p.x)< .14f+(p.y+.157f)*-.54f)) c=black;
                }
            }
            float grime=Mathf.PerlinNoise(p.x*6.6f+27f,p.y*7.2f+11f);
            float chip=Mathf.PerlinNoise(p.x*41f+72f,p.y*46f+12f);
            c*=.82f+grime*.23f+(chip-.5f)*.10f; c.a=1;
            if(edge<.044f && chip>.55f) c=Color.Lerp(c,rust,Mathf.Clamp01((.044f-edge)*20f));
            if(chip>.755f && grime>.45f) c=Color.Lerp(c,zinc,.35f);
            px[x+y*n]=c;
        }
        t.SetPixels32(px); t.Apply(true,true); return t;
    }

    static bool Line(Vector2 p,float ax,float ay,float bx,float by,float radius) {
        var a=new Vector2(ax,ay); var d=new Vector2(bx-ax,by-ay);
        float s=Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude);
        return (p-a-d*s).sqrMagnitude<radius*radius;
    }
    T Hold<T>(T value) where T:Object { owned.Add(value); return value; }
    void OnDestroy() {
        foreach(var obj in owned)
            if(obj) { if(Application.isPlaying) Destroy(obj); else DestroyImmediate(obj); }
    }
}
}
