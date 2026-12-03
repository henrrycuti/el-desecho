using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class LabWarehouseInterior : MonoBehaviour {
    public const string RootName="C1 · almacén industrial reconvertido";
    public const string OriginRoof="Cubierta industrial elevada a dos aguas";
    public const string Trusses="Cerchas de acero y tensores";
    public const string Clerestory="Lucernarios industriales";
    public const string TankService="Servicio lateral de depositos Old Factory";
    const string Assets="Sewer/OldFactory/";
    readonly List<Object> owned=new();
    static readonly Vector3 Center=new Vector3(28f,0,-30f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded-=Loaded;
        SceneManager.sceneLoaded+=Loaded;
    }
    static void Loaded(Scene scene,LoadSceneMode mode) { if(scene.name=="C1_Laboratorio") Install(scene); }

    public static LabWarehouseInterior Install(Scene scene) {
        if(scene.name!="C1_Laboratorio" || !scene.isLoaded) return null;
        var root=scene.GetRootGameObjects().FirstOrDefault(x=>x.name=="C1_Laboratorio");
        var rooms=root ? root.transform.Find("Laboratorio") : null;
        if(!rooms) return null;
        if(root.transform.Find(RootName) is Transform existing) return existing.GetComponent<LabWarehouseInterior>();
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) return null;
        var modern=rooms.Find("Sala H 8,4")!=null;
        var ceilings=new List<Renderer>(12);
        for(int x=modern?8:6;x<=(modern?10:8);x++)
            for(int z=modern?4:6;z<=(modern?7:9);z++) {
                var ceiling=rooms.Find(modern?$"Sala H {x},{z}/Techo":$"Sala {x},{z}/Techo");
                if(ceiling && ceiling.TryGetComponent<Renderer>(out var r)) ceilings.Add(r);
            }
        if(ceilings.Count!=12) return null;
        var go=new GameObject(RootName);
        go.transform.SetParent(root.transform,false);
        go.transform.localPosition=modern?new Vector3(36f,0,-22f):Center;
        var kit=go.AddComponent<LabWarehouseInterior>();
        kit.Build(shader,modern);
        // The lower roofs, colliders, rooms, lamps and level graph still exist unchanged.
        // Only the 3.3 m renderers over this central 12 x 16 m bay are suppressed.
        foreach(var ceiling in ceilings) ceiling.enabled=false;
        if(modern)
            foreach(var sign in rooms.GetComponentsInChildren<TextMesh>(true))
                if(sign.text.StartsWith("LABORATORIO 03") && sign.text.Contains("BIOSEGURIDAD NIVEL 2")
                    && sign.TryGetComponent<Renderer>(out var visual)) visual.enabled=false;
        return kit;
    }

    void Build(Shader shader,bool modern) {
        var oxide=Resources.Load<Texture2D>(Assets+"Oxido");
        var metal=Resources.Load<Texture2D>(Assets+"Metal");
        var wallMap=Resources.Load<Texture2D>(Assets+"FabricaMuro");
        var walkMap=Resources.Load<Texture2D>(Assets+"FabricaPasarela");
        var plaster=Surface(shader,wallMap,"Almacén / ladrillo y cemento oscuro",new Color(.47f,.49f,.43f),.04f,.30f);
        var roof=Surface(shader,metal,"Almacén / chapa antigua",new Color(.41f,.43f,.37f),.18f,.42f);
        var steel=Surface(shader,oxide,"Almacén / cerchas gris carbón",new Color(.48f,.54f,.48f),.26f,.41f);
        var brace=Surface(shader,metal,"Almacén / uniones y pernos",new Color(.49f,.52f,.49f),.26f,.42f);
        // Clouded night glass reads against the roof without an on-demand emission variant.
        var paneShader=Shader.Find("Universal Render Pipeline/Unlit");
        if(!paneShader) paneShader=shader;
        var pane=Hold(new Material(paneShader){name="Vidrio alto azulado"});
        var deadPane=Hold(new Material(paneShader){name="Vidrio alto empanado"});
        pane.SetColor("_BaseColor",new Color(.24f,.38f,.44f));
        deadPane.SetColor("_BaseColor",new Color(.14f,.24f,.28f));
        var walk=Surface(shader,walkMap,"Almacén / pasarela original",new Color(.59f,.63f,.52f),.18f,.44f);
        var machine=Surface(shader,oxide,"Almacén / equipo original",new Color(.53f,.57f,.48f),.18f,.44f);
        var hazard=Surface(shader,null,"Almacén / marcas amarillas gastadas",new Color(.63f,.46f,.14f),.10f,.33f);

        var shell=new StreetCinematic.Batch();
        const float edge=6f,eave=7.12f,ridge=8.88f;
        foreach(float dir in new[]{-1f,1f}) {
            // Clerestory panels are high; all original lower doors remain open at gameplay level.
            shell.Box(new Vector3(dir*6.02f,3.96f,0),new Vector3(.20f,1.36f,16.1f));
            shell.Box(new Vector3(dir*6.02f,6.76f,0),new Vector3(.20f,.71f,16.1f));
            foreach(float z in new[]{-7.36f,-3.80f,0f,3.80f,7.36f})
                shell.Box(new Vector3(dir*6.02f,5.51f,z),new Vector3(.21f,1.81f,.53f));

            var l=new Vector3(-edge,eave,dir*8); var peak=new Vector3(0,ridge,dir*8); var r=new Vector3(edge,eave,dir*8);
            shell.Box(new Vector3(0,5.21f,dir*8),new Vector3(12.08f,3.88f,.22f));
            shell.Triangle(l,peak,r); shell.Triangle(r,peak,l);
        }
        Draw(transform,"Perímetro alto del almacén",shell,plaster);

        var clad=new StreetCinematic.Batch();
        for(int i=0;i<2;i++) {
            float s=i==0?-1f:1f;
            var from=new Vector3(0,ridge,0); var to=new Vector3(s*6.10f,eave,0);
            Member(clad,from,to,.14f,16.25f);
            for(int v=1;v<=13;v++) {
                var p=Vector3.Lerp(from,to,v/14f);
                clad.Box(p-Vector3.up*.085f,new Vector3(.052f,.039f,16.12f));
            }
        }
        Draw(transform,OriginRoof,clad,roof);

        var support=new StreetCinematic.Batch(); var nodes=new StreetCinematic.Batch();
        foreach(float z in new[]{-6.66f,-2.88f,.92f,4.70f,7.45f}) {
            var left=new Vector3(-5.86f,6.98f,z); var top=new Vector3(0,8.73f,z); var right=new Vector3(5.86f,6.98f,z);
            Member(support,left,top,.148f,.20f); Member(support,top,right,.148f,.20f);
            Member(support,new Vector3(-5.86f,6.43f,z),new Vector3(5.86f,6.43f,z),.184f,.19f);
            for(int i=0;i<6;i++) {
                var bottom=new Vector3(-5.85f+(i+.5f)*1.95f,6.48f,z);
                var near=Vector3.Lerp(i<3?left:top,i<3?top:right,(i%3)/3f);
                var far=Vector3.Lerp(i<3?left:top,i<3?top:right,((i%3)+1)/3f);
                Member(support,near,bottom,.094f,.136f); Member(support,bottom,far,.094f,.136f);
                nodes.Box(bottom+Vector3.forward*.075f,new Vector3(.235f,.215f,.081f));
            }
            foreach(float side in new[]{-1f,1f}) {
                support.Box(new Vector3(side*5.88f,4.83f,z),new Vector3(.232f,3.36f,.222f));
                nodes.Box(new Vector3(side*5.83f,3.35f,z),new Vector3(.35f,.17f,.32f));
            }
        }
        foreach(float x in new[]{-4.43f,-2.27f,0,2.27f,4.43f})
            support.Box(new Vector3(x,8.65f-Mathf.Abs(x)*.282f,0),new Vector3(.125f,.13f,15.9f));
        foreach(float z in new[]{-6f,-2f,2f,6f})
            foreach(float x in new[]{-4f,0f,4f})
                nodes.Box(new Vector3(x,4.62f,z-.83f),new Vector3(.035f,3.13f,.035f));
        Draw(transform,Trusses,support,steel);
        Draw(transform,"Uniones de acero y cables suspendidos",nodes,brace);

        var windowRoot=new GameObject(Clerestory).transform; windowRoot.SetParent(transform,false);
        var frames=new StreetCinematic.Batch(); var glass=new StreetCinematic.Batch(); var smoked=new StreetCinematic.Batch();
        foreach(float side in new[]{-1f,1f}) {
            float x=side*5.96f;
            foreach(float z in new[]{-5.59f,-1.92f,1.91f,5.56f}) {
                float y=5.49f;
                foreach(float yOffset in new[]{-.75f,0,.75f})
                    frames.Box(new Vector3(x-side*.042f,y+yOffset,z),new Vector3(.123f,.065f,3.12f));
                for(int k=0;k<=5;k++) {
                    frames.Box(new Vector3(x-side*.045f,y,z-1.54f+k*.615f),new Vector3(.123f,1.53f,.056f));
                    if(k==5) continue;
                    foreach(int row in new[]{-1,1}) {
                        var tint=((k+(z>0?2:0)+(side>0?3:0)+row+9)%4==0)?smoked:glass;
                        tint.Box(new Vector3(x,y+row*.375f,z-1.54f+k*.615f+.308f),new Vector3(.053f,.707f,.580f));
                    }
                }
            }
        }
        // Visible above the entrance line of sight even when the player looks straight ahead.
        foreach(float x in new[]{-3.5f,0,3.5f}) {
            foreach(float y in new[]{4.58f,5.29f,6f}) frames.Box(new Vector3(x,y,7.83f),new Vector3(2.65f,.068f,.101f));
            for(int k=0;k<=4;k++) {
                float px=x-1.291f+k*.646f;
                frames.Box(new Vector3(px,5.29f,7.83f),new Vector3(.055f,1.47f,.113f));
                if(k<4) foreach(int row in new[]{-1,1})
                    (k==0 && row==1 ? smoked:glass).Box(new Vector3(px+.325f,5.29f+row*.36f,7.87f),
                        new Vector3(.59f,.663f,.079f));
            }
        }
        Draw(windowRoot,"Rejas finas de acero",frames,steel);
        Draw(windowRoot,"Vidrio traslúcido gastado",glass,pane);
        Draw(windowRoot,"Paños opacos de vidrio",smoked,deadPane);

        var original=new GameObject("Piezas originales Old Factory · interior").transform;
        original.SetParent(transform,false);
        Place(original,"VigasFabrica",new Vector3(.95f,5.78f,.4f),0,new Vector3(.73f,.76f,.485f),steel);
        Place(original,"PasarelaFabrica",new Vector3(5.18f,4.16f,1.1f),90,new Vector3(1.11f,1f,.335f),walk);
        if(!modern) Place(original,"MaquinaFabrica",new Vector3(-4.90f,.015f,1.20f),-12,new Vector3(.91f,.92f,.88f),machine);
        Place(original,"VentanaFabrica",new Vector3(-5.91f,4.72f,1.91f),0,new Vector3(.97f,.99f,1.03f),plaster);
        if(!modern) Place(original,"DepositosFabrica",new Vector3(4.54f,.012f,-.82f),7,new Vector3(.60f,.70f,.55f),plaster);

        // Dress the existing right-side tanks as a connected service island.
        // This is a separate visual batch: the five original assets, corridor and overhead kit stay unchanged.
        if(!modern) {
        var service=new GameObject(TankService).transform;
        service.SetParent(transform,false);
        Place(service,"Ducto",new Vector3(5.28f,.16f,.27f),-12f,new Vector3(.48f,.82f,.51f),brace);
        Place(service,"Panel",new Vector3(5.11f,.96f,-1.48f),-16f,new Vector3(.24f,.61f,.78f),machine);
        var skid=new StreetCinematic.Batch();
        skid.Box(new Vector3(4.60f,.047f,-.74f),new Vector3(1.98f,.088f,1.22f));
        foreach(float x in new[]{3.72f,5.45f}) {
            skid.Box(new Vector3(x,.101f,-.76f),new Vector3(.082f,.095f,1.23f));
            foreach(float z in new[]{-1.30f,-.22f})
                skid.Box(new Vector3(x,.154f,z),new Vector3(.145f,.052f,.147f));
        }
        skid.Box(new Vector3(5.12f,.50f,-1.43f),new Vector3(.086f,.90f,.082f));
        skid.Box(new Vector3(5.12f,.077f,-1.43f),new Vector3(.27f,.069f,.24f));
        // Dark brackets and shallow maintenance stripes stay against the tank plinth.
        Draw(service,"Bastidor de anclaje de los depositos",skid,steel);
        var caution=new StreetCinematic.Batch();
        for(int i=0;i<5;i++)
            caution.Box(new Vector3(4.02f+i*.17f,.066f,-1.357f),new Vector3(.105f,.035f,.007f),
                Quaternion.Euler(0,0,26));
        Draw(service,"Marcas gastadas del bastidor",caution,hazard);
        }

        var rails=new StreetCinematic.Batch(); var strip=new StreetCinematic.Batch();
        foreach(float z in new[]{-3.59f,-1.27f,1.06f,3.38f,5.73f}) {
            rails.Box(new Vector3(4.34f,4.66f,z),new Vector3(.061f,.93f,.063f));
            Member(rails,new Vector3(4.45f,4.10f,z),new Vector3(5.91f,3.45f,z),.092f,.091f);
        }
        foreach(float y in new[]{4.61f,5.11f}) rails.Box(new Vector3(4.34f,y,1.04f),new Vector3(.058f,.063f,9.44f));
        rails.Box(new Vector3(4.41f,4.11f,1.04f),new Vector3(.19f,.14f,9.44f));
        for(int i=0;i<11;i++)
            strip.Box(new Vector3(4.309f,4.145f,-3.31f+i*.219f),new Vector3(.008f,.055f,.116f),Quaternion.Euler(31f,0,0));
        Draw(transform,"Barandillas de la pasarela técnica",rails,steel);
        Draw(transform,"Pintura gastada de pasarela",strip,hazard);

        Accent("Reflejo frío en cerchas",new Vector3(1.48f,5.6f,4.52f),new Vector3(-1,1,-.3f),
            new Color(.59f,.78f,.85f),18f,7.3f,104f);
        Accent("Luz industrial rasante en equipos",new Vector3(-4.23f,4.96f,2.82f),new Vector3(-.19f,-.90f,-.42f),
            new Color(.92f,.80f,.60f),13.5f,6.2f,89f);
    }

    static void Member(StreetCinematic.Batch b,Vector3 a,Vector3 z,float height,float depth) {
        var d=z-a; b.Box((a+z)*.5f,new Vector3(d.magnitude,height,depth),Quaternion.FromToRotation(Vector3.right,d));
    }
    Material Surface(Shader shader,Texture2D tex,string title,Color tint,float metallic,float smooth) {
        var m=Hold(new Material(shader){name=title});
        if(tex) m.SetTexture("_BaseMap",tex);
        m.SetColor("_BaseColor",tint); m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smooth);
        return m;
    }
    void Place(Transform parent,string key,Vector3 p,float yaw,Vector3 scale,Material material) {
        var model=Resources.Load<GameObject>(Assets+key);
        if(!model) return;
        var pivot=new GameObject(key).transform; pivot.SetParent(parent,false);
        pivot.localPosition=p; pivot.localRotation=Quaternion.Euler(0,yaw,0); pivot.localScale=scale;
        var copy=Instantiate(model,pivot,false);
        foreach(var r in copy.GetComponentsInChildren<MeshRenderer>(true)) {
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length;i++) mats[i]=material;
            r.sharedMaterials=mats; r.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
    void Draw(Transform parent,string name,StreetCinematic.Batch batch,Material mat) {
        var g=new GameObject(name); g.transform.SetParent(parent,false);
        g.AddComponent<MeshFilter>().sharedMesh=Hold(batch.Make());
        var r=g.AddComponent<MeshRenderer>(); r.sharedMaterial=mat; r.shadowCastingMode=ShadowCastingMode.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    }
    void Accent(string name,Vector3 p,Vector3 direction,Color color,float intensity,float range,float cone) {
        var g=new GameObject(name); g.transform.SetParent(transform,false); g.transform.localPosition=p;
        g.transform.localRotation=Quaternion.LookRotation(direction.normalized);
        var l=g.AddComponent<Light>(); l.type=LightType.Spot; l.color=color;
        l.intensity=intensity; l.range=range; l.spotAngle=cone; l.innerSpotAngle=cone*.61f; l.shadows=LightShadows.None;
    }
    T Hold<T>(T item) where T:Object { owned.Add(item); return item; }
    void OnDestroy() {
        foreach(var o in owned)
            if(o) {if(Application.isPlaying) Destroy(o);else DestroyImmediate(o);}
    }
}
}
