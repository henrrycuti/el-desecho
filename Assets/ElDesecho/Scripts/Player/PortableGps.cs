using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


namespace ElDesecho {
public sealed class PortableGps : MonoBehaviour {
    public bool IsOpen {get;private set;}
    public bool DrawingPower => IsOpen && Equipment.Gps && Equipment.GpsCharge>0 && view && view.activeSelf;
    FirstPersonController player;
    GameObject view, screen, arrow;
    TextMesh readout;
    float readoutWidth, readoutHeight;
    Vector3 readoutCenter;
    Material shell, arrowInk, black, cell, terminals, moduleMaterial;
    Mesh triangle;
    readonly List<GameObject> batteries=new();
    float raise,nextRead;
    bool showAtStart;

    public void Install(FirstPersonController p) {
        player=p;
        if(!p.head)return;
        var scene=p.gameObject.scene.name;
        if(!(scene.StartsWith("P0_") || scene.StartsWith("P1_") || scene.StartsWith("C")))return;
        showAtStart=scene is "P0_Calle" or "P1_Alcantarilla";
        bool sewer=scene=="P1_Alcantarilla";
        SceneLighting.Apply(p, sewer);
        var lit=Shader.Find("Universal Render Pipeline/Lit");
        if(!lit)return;
        Material Mat(string name,Color color,Color emission){
            var m=new Material(lit){name=name};m.SetColor("_BaseColor",color);
            m.SetFloat("_Smoothness",.26f);m.SetColor("_EmissionColor",emission);
            if(emission.maxColorComponent>0f)m.EnableKeyword("_EMISSION");return m;
        }
        shell=Mat("Carcasa GPS mate",new Color(.10f,.13f,.13f),Color.black);
        black=Mat("Cristal GPS mate",new Color(.026f,.046f,.038f),Color.black);
        var ink = new Color(.36f,.58f,.38f);
        var unlit=Shader.Find("Universal Render Pipeline/Unlit");
        arrowInk=unlit ? new Material(unlit){name="Flecha LCD GPS"} : Mat("Flecha LCD GPS",ink,Color.black);
        arrowInk.SetColor("_BaseColor",ink);
        foreach(var mat in new[]{shell,black,arrowInk}) {
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.12f);
            if(mat.HasProperty("_SpecularHighlights"))mat.SetFloat("_SpecularHighlights",0);
            if(mat.HasProperty("_EnvironmentReflections"))mat.SetFloat("_EnvironmentReflections",0);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }
        cell=Mat("Pila de repuesto",new Color(.68f,.40f,.08f),new Color(.27f,.12f,.018f));
        terminals=Mat("Terminales",new Color(.58f,.63f,.61f),new Color(.12f,.14f,.11f));
        view=new GameObject("GPS de mano");
        view.transform.SetParent(p.head,false);
        bool original=MountRadarModule(view.transform,out var glass);
        if(!original) {
        Box(view.transform,"Marco",Vector3.zero,new Vector3(.125f,.146f,.029f),shell);
        Box(view.transform,"Cristal",new Vector3(0,.009f,-.016f),new Vector3(.108f,.103f,.003f),black);
        for(int i=-1;i<=1;i++) Box(view.transform,"Tecla",new Vector3(i*.025f,-.054f,-.017f),new Vector3(.018f,.009f,.005f),shell);
        Box(view.transform,"Antena",new Vector3(.048f,.085f,.003f),new Vector3(.014f,.045f,.014f),shell);
        }
        screen=new GameObject("Lectura GPS");screen.transform.SetParent(view.transform,false);
        if(original)screen.transform.localPosition=glass;
        var label=new GameObject("Destino y bateria");label.transform.SetParent(screen.transform,false);
        label.transform.localPosition=original?new Vector3(0,-.002f,-.0045f):new Vector3(0,.021f,-.022f);
        readout=label.AddComponent<TextMesh>();
        readout.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if(readout.font) label.GetComponent<MeshRenderer>().sharedMaterial=readout.font.material; readout.anchor=TextAnchor.UpperCenter;readout.alignment=TextAlignment.Center;
        readout.fontSize=56;readout.characterSize=original?.0022f:.00315f;readout.lineSpacing=.89f;
        readout.color=new Color(.50f,.67f,.51f);
        // Inset the displayed glyphs from the curved bezel, independent of the destination length.
        readoutWidth=original?.046f:.083f;
        readoutHeight=original?.023f:.039f;
        readoutCenter=original?new Vector3(0,-.012f,-.0045f):new Vector3(0,.000f,-.022f);
        arrow=new GameObject("Flecha de ruta");arrow.transform.SetParent(screen.transform,false);
        arrow.transform.localPosition=original?new Vector3(0,.016f,-.005f):new Vector3(0,.042f,-.023f); if(original)arrow.transform.localScale=Vector3.one*.60f;
        triangle=new Mesh{name="Indicador GPS"};
        triangle.vertices=new[]{new Vector3(0,.014f,0),new Vector3(.011f,-.008f,0),new Vector3(-.011f,-.008f,0)};
        triangle.triangles=new[]{0,1,2,0,2,1};triangle.RecalculateNormals();
        arrow.AddComponent<MeshFilter>().sharedMesh=triangle;
        arrow.AddComponent<MeshRenderer>().sharedMaterial=arrowInk;
        TripoJournalist.Mount(view.transform,"Left",3);
        view.SetActive(false);
        PlaceBatteries();
    }

    bool MountRadarModule(Transform parent,out Vector3 glass) {
        const string resource="ViewModels/GpsRadarModule/";
        glass=default;
        var prefab=Resources.Load<GameObject>(resource+"GpsModule_Final");
        var tex=Resources.Load<Texture2D>(resource+"DefaultMaterial_Albedo");
        if(!prefab||!tex)return false;
        var prop=Instantiate(prefab,parent,false);
        prop.name="GPS Radar Module - MaarenMaes";
        prop.transform.localPosition=Vector3.zero; prop.transform.localRotation=Quaternion.Euler(0,180,0);
        var parts=prop.GetComponentsInChildren<MeshRenderer>(true);
        MeshRenderer frame=null,lcd=null;
        foreach(var part in parts) {
            if(part.name=="GadgetBase_lo")frame=part;
            if(part.name=="ImagePlane")lcd=part;
        }
        if(!frame||!lcd||frame.bounds.size.y<.001f){
            prop.SetActive(false);if(Application.isPlaying)Destroy(prop);else DestroyImmediate(prop);return false;
        }
        float factor=.142f/frame.bounds.size.y;
        prop.transform.localScale*=factor;
        prop.transform.localPosition-=parent.InverseTransformPoint(frame.transform.TransformPoint(frame.localBounds.center));
        glass=parent.InverseTransformPoint(lcd.transform.TransformPoint(lcd.localBounds.center));
        moduleMaterial=new Material(shell){name="GPS Radar Module / material original"};
        moduleMaterial.SetTexture("_BaseMap",tex);moduleMaterial.SetColor("_BaseColor",new Color(.78f,.82f,.80f));
        var normal=Resources.Load<Texture2D>(resource+"DefaultMaterial_Normal");
        if(normal){moduleMaterial.SetTexture("_BumpMap",normal);moduleMaterial.EnableKeyword("_NORMALMAP");}
        var metal=Resources.Load<Texture2D>(resource+"DefaultMaterial_MetallicSmoothness");
        if(metal){moduleMaterial.SetTexture("_MetallicGlossMap",metal);moduleMaterial.SetFloat("_Smoothness",.12f);moduleMaterial.EnableKeyword("_METALLICSPECGLOSSMAP");}
        var ao=Resources.Load<Texture2D>(resource+"DefaultMaterial_AO");
        if(ao){moduleMaterial.SetTexture("_OcclusionMap",ao);moduleMaterial.SetFloat("_OcclusionStrength",.65f);moduleMaterial.EnableKeyword("_OCCLUSIONMAP");}
        foreach(var part in parts){
            part.sharedMaterial=part==lcd?black:moduleMaterial;
            // Receive scene lighting instead of carrying a view-model fill light.
            part.renderingLayerMask=1u;
            part.shadowCastingMode=ShadowCastingMode.Off;part.receiveShadows=false;part.lightProbeUsage=LightProbeUsage.BlendProbes;
        }
        foreach(var c in prop.GetComponentsInChildren<Collider>(true))c.enabled=false;
        return true;
    }

    static void Box(Transform parent,string title,Vector3 pos,Vector3 size,Material material) =>
        Part(parent,title,PrimitiveType.Cube,pos,size,material);
    static void Part(Transform parent,string title,PrimitiveType type,Vector3 pos,Vector3 scale,Material material) {
        var o=GameObject.CreatePrimitive(type);o.name=title;
        var c=o.GetComponent<Collider>();c.enabled=false;
        if(Application.isPlaying)Destroy(c);else DestroyImmediate(c);
        o.transform.SetParent(parent,false);o.transform.localPosition=pos;o.transform.localScale=scale;
        var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
    }

    public void Toggle(){if(view && Equipment.Gps){showAtStart=false;IsOpen=!IsOpen;nextRead=0;}}
    public void Fold(){IsOpen=false;}
    public void StowForInteraction(){
        Fold();
        raise=0;
        if(view)view.SetActive(false);
    }
    void LateUpdate()=>Tick(Time.deltaTime); public void Tick(float delta) {
        if(!view || !player)return;
        bool blocked=player.InputLocked || (player.EvidenceCamera && player.EvidenceCamera.RaiseAmount>.10f) ||
           (ObjectiveManager.Instance && ObjectiveManager.Instance.InDialogue) || (ChapterManager.Instance && ChapterManager.Instance.Busy);
        if(!Equipment.Gps || blocked) Fold();
        else if(showAtStart && Time.timeScale>0f){showAtStart=false;IsOpen=true;nextRead=0f;}
        if(Time.timeScale==0f)return;
        raise=Mathf.MoveTowards(raise,IsOpen?1:0,delta*5f);
        float t=Mathf.SmoothStep(0,1,raise);
        view.transform.localPosition=Vector3.Lerp(new Vector3(-.22f,-.33f,.25f),new Vector3(-.147f,-.105f,.28f),t);
        view.transform.localRotation=Quaternion.Euler(Mathf.Lerp(60,-7,t),12,Mathf.Lerp(22,5,t));
        view.SetActive(raise>0);
        if(raise>0) Refresh();
    }
    public void Refresh(){
        if(!screen || Time.unscaledTime<nextRead)return;
        nextRead=Time.unscaledTime+.15f;
        var o=ObjectiveManager.Instance;
        Vector3 target=default;float meters=0;
        bool charged=Equipment.GpsCharge>0;
        bool route=charged && o && o.TryGetGpsGuide(player.transform.position,out target,out meters);
        arrow.SetActive(route);
        if(route){
            var to=target-player.transform.position;to.y=0;
            arrow.transform.localRotation=Quaternion.Euler(0,0,Vector3.SignedAngle(player.transform.forward,to,Vector3.up));
        }
        string name=route?o.GpsDestination:"";
        if(string.IsNullOrWhiteSpace(name))name="OBJETIVO";
        if(name.Length>15)name=name.Substring(0,15);
        SetReadout(!charged?"SIN PILA":route?name+"\n"+Mathf.RoundToInt(meters)+" m | "+Mathf.CeilToInt(Equipment.GpsCharge*100)+"%":
           "SIN RUTA\n"+Mathf.CeilToInt(Equipment.GpsCharge*100)+"%");
    }

    void SetReadout(string value) {
        if(readout.text==value)return;
        readout.text=value;
        var rect=readout.GetComponent<MeshRenderer>().localBounds;
        float scale=Mathf.Min(1f,Mathf.Min(readoutWidth/Mathf.Max(.0001f,rect.size.x),readoutHeight/Mathf.Max(.0001f,rect.size.y)));
        readout.transform.localScale=new Vector3(scale,scale,1);
        readout.transform.localPosition=readoutCenter-Vector3.Scale(rect.center,new Vector3(scale,scale,0));
    }

    void PlaceBatteries(){
        Physics.SyncTransforms();
        var candidates=new List<Transform>();
        var scene=player.gameObject.scene;
        foreach(var spawn in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
            if(spawn.gameObject.scene==scene)candidates.Add(spawn.transform);
        foreach(var i in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
            if(i.gameObject.scene==scene && i.onlyWhenObjective)candidates.Add(i.transform);
        candidates.Sort((a,b)=>{
            int kinds=(a.GetComponent<SpawnPoint>()?0:1).CompareTo(b.GetComponent<SpawnPoint>()?0:1);
            if(kinds!=0)return kinds;
            int x=a.position.x.CompareTo(b.position.x);return x!=0?x:a.position.z.CompareTo(b.position.z);
        });
        foreach(var target in candidates) {
            if(batteries.Count>=9) break;
            foreach(var f in new[]{target.right,target.forward,-target.right,-target.forward}) {
                var from=target.position+Vector3.up*.58f;
                var spot=from+f*.87f;
                if(Physics.Linecast(from,spot,~0,QueryTriggerInteraction.Ignore))continue;
                if(!Physics.Raycast(spot+Vector3.up*.73f,Vector3.down,out var floor,2.6f,~0,QueryTriggerInteraction.Ignore)
                    || floor.normal.y<.72f || floor.collider.GetComponentInParent<FirstPersonController>())continue;
                var p=floor.point+Vector3.up*.13f;
                if(batteries.Exists(x=>(x.transform.position-p).sqrMagnitude<11f*11f) ||
                    Physics.CheckSphere(p,.095f,~0,QueryTriggerInteraction.Ignore))continue;
                var go=new GameObject("Recoger pilas");go.transform.position=p;
                string id=scene.name+"/pila/"+Mathf.RoundToInt(p.x*10)+"/"+Mathf.RoundToInt(p.y*10)+"/"+Mathf.RoundToInt(p.z*10);
                var use=go.AddComponent<Interactable>();use.prompt="Recoger pilas";use.give="pila";use.eventId=id;
                use.hideOnUse=true;use.onlyWhenObjective=false;
                if(scene.name.Contains("_Ruta_"))RouteSupplies.Highlight(use,"PILAS");
                var hit=go.AddComponent<SphereCollider>();hit.radius=.23f;hit.isTrigger=true;
                for(int b=-1;b<=1;b+=2){
                    var pp=new Vector3(b*.025f,0,0);
                    Part(go.transform,"Pila",PrimitiveType.Cylinder,pp,new Vector3(.026f,.037f,.026f),cell);
                    Part(go.transform,"Terminal",PrimitiveType.Cylinder,pp+Vector3.up*.039f,new Vector3(.016f,.004f,.016f),terminals);
                }
                batteries.Add(go);if(Equipment.PickedBattery(id))go.SetActive(false);
                break;
            }
        }
    }
    void OnDestroy(){
        foreach(var o in batteries)if(o)Destroy(o);
        foreach(var o in new Object[]{shell,arrowInk,black,cell,terminals,triangle,moduleMaterial})if(o)Destroy(o);
    }
}
}
