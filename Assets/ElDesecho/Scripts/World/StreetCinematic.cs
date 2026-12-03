using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Visual-only street dressing. The serialized route, collision and objectives remain authoritative.
public sealed class StreetCinematic : MonoBehaviour {
    readonly List<Object> assets = new();
    readonly Dictionary<Material, Batch> batches = new();
    System.Random random;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= UponLoad;
        SceneManager.sceneLoaded += UponLoad;
    }

    static void UponLoad(Scene scene, LoadSceneMode mode) {
        if (scene.name == "P0_Calle") Install(scene);
    }

    public static StreetCinematic Install(Scene scene) {
        if (scene.name != "P0_Calle" || !scene.isLoaded) return null;
        foreach (var root in scene.GetRootGameObjects()) {
            var city=root.transform.Find("Ciudad");
            if (!city) continue;
            var prior=city.GetComponentInChildren<StreetCinematic>(true);
            if(prior) return prior;
            var go=new GameObject("Acabado cinematografico");
            go.transform.SetParent(city,false);
            go.AddComponent<StreetRainAudio>();
            var treatment=go.AddComponent<StreetCinematic>();
            treatment.Decorate(city);
            return treatment;
        }
        return null;
    }

    void Decorate(Transform city) {
        random = new System.Random(47821);
        var road=city.Find("Calzada");
        var oldWalls=city.Find("Edificio norte oeste");
        var brickWall=city.Find("Fondo del callejon");
        var pane = FindChildRenderer(city,"Ventana");
        var roadBase = MaterialOf(road);
        var wallBase = MaterialOf(oldWalls);
        var brickBase = MaterialOf(brickWall);
        if (!roadBase || !wallBase || !brickBase || !pane) return;
        var renderers=city.GetComponentsInChildren<Renderer>(true);
        foreach(var r in renderers)
            if(r.name=="Ventana" || r.name=="VentanaEncendida" || r.name=="Charco") r.enabled=false;

        var pavement = Clone(roadBase, new Color(.39f,.44f,.425f), .73f);
        pavement.SetFloat("_BumpScale",1.32f);
        road.GetComponent<Renderer>().sharedMaterial=pavement;
        var gray=Clone(wallBase,new Color(.34f,.37f,.34f),.30f);
        var brown=Clone(brickBase,new Color(.37f,.33f,.29f),.32f);
        var muted=Clone(wallBase,new Color(.28f,.32f,.31f),.34f);
        var mortar=Clone(wallBase,new Color(.18f,.20f,.18f),.41f);
        var firstPost=FindChildRenderer(city,"Poste");
        var hardware=firstPost ? firstPost.sharedMaterial : wallBase;
        var oldIron=Clone(hardware,new Color(.285f,.33f,.325f),.48f);
        var postMetal=Clone(hardware,new Color(.42f,.48f,.46f),.57f);
        var weatheredBase=Clone(hardware,new Color(.34f,.27f,.20f),.36f);
        gray.SetFloat("_BumpScale",1.38f);
        brown.SetFloat("_BumpScale",1.55f);
        muted.SetFloat("_BumpScale",1.40f);
        var stains = MakeStains();
        var coolerLens = MakeLampLens(new Color(.78f,.94f,.86f));
        var warmerLens = MakeLampLens(new Color(.99f,.89f,.66f));
        var dark=Clone(pane.sharedMaterial,new Color(.075f,.103f,.101f),.77f);
        var oldLit = FindChildRenderer(city,"VentanaEncendida");
        var warm = oldLit ? oldLit.sharedMaterial : Clone(pane.sharedMaterial,new Color(.32f,.25f,.14f),.63f);
        var pool=Clone(roadBase,new Color(.275f,.33f,.315f),.93f);
        pool.SetFloat("_BumpScale",.63f);
        var plates = new[]{gray,brown,muted};

        var industrial=new StreetIndustrial(this,roadBase.shader);
        // Only a handful of foreground masses; keep the more distant walls as cheap silhouettes.
        if(!industrial.Facade("BrickWorks",-32.5f,25f,15f,+1f,0))
            Facade(-45,-20,7,-1,14,plates,mortar,oldIron,dark,warm,stains,0);
        if(!industrial.Facade("Warehouse",-6f,27f,12f,+1f,0))
            Facade(-20,8,7,-1,14,plates,mortar,oldIron,dark,warm,stains,0);
        if(!industrial.Facade("BrickDepot",28.5f,32f,11f,+1f,180))
            Facade(12,45,7,-1,11,plates,mortar,oldIron,dark,warm,stains,2);
        Facade(-45,-28,-7,1,10,plates,mortar,oldIron,dark,warm,stains,1);
        if(!industrial.Facade("Workshop",-14f,28f,10f,-1f,180))
            Facade(-28,0,-7,1,12,plates,mortar,oldIron,dark,warm,stains,1);
        Facade(0,45,-7,1,12,plates,mortar,oldIron,dark,warm,stains,1);

        industrial.ExpandDistrict();
        var silt=Clone(roadBase,new Color(.14f,.185f,.14f),.58f);
        var reeds=Clone(roadBase,new Color(.27f,.37f,.162f),.38f);
        var dryReeds=Clone(roadBase,new Color(.36f,.32f,.15f),.29f);
        industrial.Reeds(For(silt),For(reeds),For(dryReeds));
        var rootSoil=Clone(roadBase,new Color(.32f,.238f,.142f),.23f);
        var rootRubble=Clone(brickBase,new Color(.43f,.41f,.345f),.28f);
        foreach(var (site,height,yaw) in new[]{
            (new Vector3(-19.1f,.20f,-6.12f),4.49f,-22f),
            (new Vector3(-1.5f,.20f,6.12f),5.02f,143f),
            (new Vector3(33.1f,.20f,6.15f),4.76f,68f)}) {
            industrial.Tree(site,height,yaw);
            industrial.OvergrownRoots(site,For(rootSoil),For(rootRubble),For(reeds),For(dryReeds));
        }

        foreach(float x in new[]{-33.0f,-21.7f,-7.5f,3.0f,18.0f,31.0f}) {
            float z=x>-5f || x<-30f ? 3.61f : -3.63f;
            Puddle(pool,x,z,1.78f,.41f);
        }

        for (int i=0;i<24;i++) {
            float x=-41f+i*3.63f+Jitter(.75f);
            float z=(i%5==0 ? Jitter(1.3f) : (i%2==0 ? -1f : 1f)*(3.02f+Jitter(.55f)));
            Puddle(pool,x,z,.7f+(float)random.NextDouble()*1.7f,.24f+(float)random.NextDouble()*.60f);
        }
        for(int i=0;i<20;i++) {
            float x=-42+i*4.3f;
            Beam(oldIron,new Vector3(x,.008f,-3.75f),new Vector3(.39f,.015f,.25f));
            for(int k=0;k<5;k++) Beam(mortar,new Vector3(x-.15f+k*.075f,.019f,-3.75f),
                new Vector3(.028f,.010f,.20f));
        }
        foreach(var light in city.GetComponentsInChildren<Light>(true)) {
            if(light.name=="Luz de farola") RefreshLamp(light,postMetal,oldIron,weatheredBase,coolerLens,warmerLens);
        }
        DressManhole(city,gray,brown,mortar,oldIron,postMetal,weatheredBase,dark,stains);
        TuckQuarantineBin(city);
        AddPassableFence(hardware,postMetal);
        SewerTrafficSigns.InstallStreet(city);
        DressLivedInStreet(city,pool,oldIron,weatheredBase);
        RoadRainImpacts();
        RenderSettings.ambientLight=new Color(.102f,.124f,.112f);
        RenderSettings.fogColor=new Color(.057f,.091f,.083f);
        RenderSettings.fogDensity=.035f;
        var fill = new GameObject("Luz fria del cielo").AddComponent<Light>();
        fill.transform.SetParent(transform,false);
        fill.type=LightType.Directional;
        fill.shadows=LightShadows.None;
        StreetNight.Apply(city.gameObject.scene,this,fill);
        // Guide the eye past the quarantine plate without brightening the whole street.
        var hatchLight = new GameObject("Luz de paso / tapa de alcantarilla").AddComponent<Light>();
        hatchLight.transform.SetParent(transform,false);
        hatchLight.transform.localPosition=new Vector3(11.32f,2.75f,19.35f);
        hatchLight.transform.localRotation=Quaternion.LookRotation(new Vector3(10f,.2f,21f)-hatchLight.transform.localPosition);
        hatchLight.type=LightType.Spot;
        hatchLight.color=new Color(.75f,.86f,.83f);
        hatchLight.intensity=9f;
        hatchLight.range=6f;
        hatchLight.spotAngle=71f;
        hatchLight.shadows=LightShadows.None;
        foreach (var entry in batches) {
            var draw=new GameObject("Calle / "+entry.Key.name);
            draw.transform.SetParent(transform,false);
            draw.AddComponent<MeshFilter>().sharedMesh=Keep(entry.Value.Make());
            var rr=draw.AddComponent<MeshRenderer>();
            rr.sharedMaterial=entry.Key; rr.shadowCastingMode=ShadowCastingMode.Off; rr.receiveShadows=true;
        }
        batches.Clear();
        foreach(var root in city.gameObject.scene.GetRootGameObjects())
            foreach(var rain in root.GetComponentsInChildren<ParticleSystem>(true))
                if(rain.name=="Lluvia") {
                    TuneRain(rain);
                    return;
                }
    }

    void Facade(float begin,float end,float face,float sign,float total,Material[] wall,Material trim,Material iron,Material glass,Material warm,Material stains,int seed) {
        float F(float depth)=>face+sign*depth;
        for(float a=begin+ .14f; a < end-.36f; ) {
            float width=Mathf.Min(end-a-.10f, 5.05f + (float)random.NextDouble()*3.9f);
            float x=a+width*.5f;
            float ln=2.78f+Jitter(.22f), parapet=total-.12f;
            var mat=wall[seed%wall.Length];
            Beam(mat,new Vector3(x,total*.5f,F(.035f)),new Vector3(width-.12f,total,.075f));
            Beam(trim,new Vector3(x,.37f,F(.09f)),new Vector3(width-.12f,.73f,.18f));
            if (stains) {
                var batch=For(stains);
                for(int k=0;k<4;k++) {
                    float markX=a+width*(.16f+.23f*k)+Jitter(.22f);
                    float height=1.15f+(float)random.NextDouble()*2.8f;
                    batch.Decal(new Vector3(markX,.67f+height*.5f,F(.078f)),Vector3.right*sign*(.28f+Jitter(.08f)),Vector3.up*height*.5f,k%2==0);
                }
                if(seed%2==0) batch.Decal(new Vector3(x,4.39f,F(.078f)),Vector3.right*sign*width*.38f,Vector3.up*.40f,true);
            }
            Beam(trim,new Vector3(a+.08f,total*.48f,F(.09f)),new Vector3(.22f,total-.15f,.23f));
            Beam(mat,new Vector3(x,ln+.72f,F(.10f)),new Vector3(width-.13f,.22f,.28f));
            Beam(trim,new Vector3(x,parapet,F(.13f)),new Vector3(width,.19f,.36f));
            if(seed%3!=1) {
                float doorW=Mathf.Min(width*.65f,3.4f);
                Beam(trim,new Vector3(x,1.77f,F(.091f)),new Vector3(doorW+.34f,3.24f,.20f));
                Beam(iron,new Vector3(x,1.69f,F(.198f)),new Vector3(doorW,2.95f,.065f));
                for(int j=0;j<16;j++)
                    Beam(trim,new Vector3(x,.27f+j*.18f,F(.239f)),new Vector3(doorW,.028f,.024f));
            } else {
                Beam(iron,new Vector3(x,1.38f,F(.155f)),new Vector3(1.22f,2.48f,.14f));
                Beam(trim,new Vector3(x+.31f,1.27f,F(.25f)),new Vector3(.06f,.26f,.09f));
            }
            int columns=width>5.9f?3:2;
            for(float y=5.07f;y<total-.87f;y+=3.08f) {
                for(int i=0;i<columns;i++) {
                    float xp=a+(i+.5f)*width/columns, ww=1.38f+Jitter(.18f);
                    Beam(trim,new Vector3(xp,y,F(.105f)),new Vector3(ww+.20f,1.48f,.13f));
                    Beam((seed+i)%9==6 ? warm:glass,new Vector3(xp,y+.038f,F(.177f)),new Vector3(ww,1.28f,.038f));
                    Beam(iron,new Vector3(xp,y+.04f,F(.202f)),new Vector3(.045f,1.27f,.065f));
                    Beam(iron,new Vector3(xp,y+.1f,F(.202f)),new Vector3(ww,.045f,.065f));
                    Beam(mat,new Vector3(xp,y-.69f,F(.166f)),new Vector3(ww+.28f,.13f,.25f));
                }
            }
            if(seed%2==0) {
                float xp=a+width-.48f;
                Beam(iron,new Vector3(xp,total*.5f,F(.26f)),new Vector3(.13f,total-.24f,.13f));
                for(float y=1.2f;y<total;y+=2.25f)
                    Beam(trim,new Vector3(xp,y,F(.20f)),new Vector3(.23f,.10f,.29f));
                Beam(iron,new Vector3(x+.55f,3.05f,F(.23f)),new Vector3(1.15f,.55f,.19f));
                for(int k=0;k<5;k++) Beam(trim,new Vector3(x+.55f,2.86f+k*.091f,F(.34f)),new Vector3(1.05f,.032f,.034f));
            }
            a+=width+.10f; seed++;
        }
    }

    void AddPassableFence(Material metal, Material fasteners) {
        var iron=Clone(metal,new Color(.30f,.32f,.295f),.48f);
        var rim=Clone(metal,new Color(.48f,.50f,.46f),.58f);
        var wire=Clone(metal,new Color(.53f,.54f,.49f),.53f);
        var model=Resources.Load<GameObject>("Street/Fence/RejaModular");
        var meshMaterial=StreetFenceVisual.MakeMaterial();
        if (meshMaterial) assets.Add(meshMaterial);
        const float z=8.15f;
        // Two fixed sections leave a real, unobstructed 2.30 m opening on the route.
        foreach(var ends in new[]{(a:8.02f,b:9.22f),(a:11.52f,b:11.98f)}) {
            float mid=(ends.a+ends.b)*.5f, length=ends.b-ends.a;
            var section=new GameObject("Tramo fijo de reja");
            section.transform.SetParent(transform,false);
            section.transform.localPosition=new Vector3(mid,.975f,z);
            section.AddComponent<BoxCollider>().size=new Vector3(length+.064f,1.57f,.106f);
            if (StreetFenceVisual.Attach(model, meshMaterial, section.transform, length)) {
                // Weathered posts and rails catch the street lighting, keeping a fine mesh readable in the dark.
                foreach(float x in new[]{ends.a,ends.b}) {
                    For(rim).Pipe(new[]{new Vector3(x,.20f,z-.02f),new Vector3(x,1.66f,z-.02f),new Vector3(x,1.80f,z-.02f)},
                        new[]{.036f,.036f,.025f},8);
                    Beam(fasteners,new Vector3(x,.235f,z),new Vector3(.12f,.047f,.12f));
                }
                // Two clipped diagonal line families make the physical mesh readable without
                // relying on subpixel atlas opacity. The existing batch creates one wire mesh.
                const float bottom=.27f, height=1.40f, pitch=.115f;
                foreach(int direction in new[]{-1,1}) {
                    for(float start=-height+pitch*.30f;start<length;start+=pitch) {
                        float a=Mathf.Max(0f,-start), b=Mathf.Min(height,length-start);
                        if (b-a < .008f) continue;
                        float left=direction>0?ends.a:ends.b;
                        Vector3 low=new Vector3(left+direction*(start+a),bottom+a,z-.026f);
                        Vector3 high=new Vector3(left+direction*(start+b),bottom+b,z-.026f);
                        For(wire).Pipe(new[]{low,high},new[]{.0046f,.0046f},4);
                    }
                }
                foreach(float y in new[]{.25f,1.68f})
                    Beam(rim,new Vector3(mid,y,z-.022f),new Vector3(length,.036f,.041f));
                continue;
            }
            for(int n=0;n<=8;n++) {
                float x=Mathf.Lerp(ends.a,ends.b,n/8f);
                bool edge=n==0 || n==8;
                float r=edge?.048f:.016f;
                For(iron).Pipe(new[]{new Vector3(x,.20f,z),new Vector3(x,1.64f,z),new Vector3(x,1.81f,z)},
                    new[]{r,r,r*.67f},edge?8:6);
                if(edge) Beam(fasteners,new Vector3(x,.236f,z),new Vector3(.138f,.048f,.145f));
            }
            for(int n=0;n<3;n++) Beam(iron,new Vector3(mid,.35f+n*.63f,z),new Vector3(length,.043f,.057f));
        }
    }

    static void TuckQuarantineBin(Transform city) {
        var bin=city.Find("Contenedor");
        if(!bin) return;
        // The stock 1.20 m wide bin sticks into the oblique sightline from the right
        // quarantine plate to the hatch. Keep it and its collider, tucked to the flank.
        var pos=bin.localPosition;
        pos.x=11.60f;
        pos.z=13.18f;
        bin.localPosition=pos;
        var scale=bin.localScale;
        scale.x=.61f;
        bin.localScale=scale;
    }

    void DressManhole(Transform city, Material gray, Material brick, Material trim, Material iron,
        Material rim, Material lid, Material dark, Material stains) {
        var service=city.parent.Find("Entrada de mantenimiento");
        if(!service) return;
        var cover=service.Find("Tapa de mantenimiento");
        var fixedFrame=service.Find("Marco de la tapa");
        var hole=service.Find("Hueco de la escalera");
        if(!cover || !fixedFrame || !hole) return;

        foreach(var t in new[]{cover,fixedFrame,hole})
            if(t.TryGetComponent<Renderer>(out var old)) old.enabled=false;
        Vector3 C(float x,float y,float z) => transform.InverseTransformPoint(service.TransformPoint(new Vector3(x,y,z)));
        var fixedRim=For(rim);
        fixedRim.Annulus(C(0,.015f,0),.565f,.78f,.018f);
        fixedRim.Annulus(C(0,.046f,0),.654f,.749f,.022f);
        fixedRim.Annulus(C(0,.055f,0),.602f,.623f,.010f);
        For(dark).Annulus(C(0,.008f,0),0,.598f,0);
        for(int n=0;n<8;n++) {
            float a=n*Mathf.PI/4;
            var screw=C(.703f*Mathf.Cos(a),.066f,.703f*Mathf.Sin(a));
            For(iron).Pipe(new[]{screw-Vector3.up*.009f,screw+Vector3.up*.010f},new[]{.023f,.021f},6);
        }
        var disk=new Batch();
        disk.Pipe(new[]{new Vector3(0,.039f,0),new Vector3(0,.067f,0),new Vector3(0,.088f,0)},
            new[]{.557f,.602f,.585f},48);
        disk.Annulus(new Vector3(0,.093f,0),.53f,.553f,.007f);
        for(int x=-5;x<=5;x++)
            for(int z=-5;z<=5;z++) {
                if(x*x+z*z>26 || (z==0 && Mathf.Abs(x)<3)) continue;
                disk.Box(new Vector3(x*.098f,.093f,z*.098f),new Vector3(.060f,.014f,.028f));
            }
        var part=new GameObject("Tapa redonda de hierro fundido");
        part.transform.SetParent(service,false);
        part.transform.SetParent(cover,true); // the existing EventMover carries the new visible lid
        part.AddComponent<MeshFilter>().sharedMesh=Keep(disk.Make());
        var plate=part.AddComponent<MeshRenderer>();
        plate.sharedMaterial=lid;
        plate.shadowCastingMode=ShadowCastingMode.Off;

        for (int side=-1;side<=1;side+=2) {
            float face=10f+side*2.03f;
            // Extend the existing buildings past the end of their original side walls.
            // Neither the extension nor decorative details enter the original four-metre passage.
            Beam(side<0?brick:gray,new Vector3(face+side*2.9f,4.40f,23.36f),new Vector3(5.8f,8.8f,5.05f));
            var boundary=new GameObject(side<0 ? "Limite lateral oeste" : "Limite lateral este");
            boundary.transform.SetParent(transform,false);
            boundary.transform.localPosition=new Vector3(face+side*2.9f,4.40f,23.555f);
            boundary.AddComponent<BoxCollider>().size=new Vector3(5.8f,8.8f,5.11f);
            for(int z=0;z<5;z++) {
                float zp=14.25f+z*2.46f;
                Beam(side<0?brick:gray,new Vector3(face,4.4f,zp),new Vector3(.16f,8.8f,2.48f));
                Beam(trim,new Vector3(face-side*.1f,.30f,zp),new Vector3(.16f,.6f,2.47f));
                if(z%2==0) {
                    Beam(trim,new Vector3(face-side*.115f,2.75f,zp),new Vector3(.18f,1.0f,.91f));
                    Beam(dark,new Vector3(face-side*.225f,2.76f,zp),new Vector3(.04f,.80f,.71f));
                    for(int k=-2;k<=2;k++)
                        Beam(iron,new Vector3(face-side*.25f,2.76f,zp+k*.14f),new Vector3(.05f,.84f,.030f));
                } else {
                    var bottom=new Vector3(face-side*.18f,.28f,zp);
                    For(iron).Pipe(new[]{bottom,bottom+Vector3.up*5.90f},new[]{.064f,.064f},10);
                }
                if(stains) For(stains).Decal(new Vector3(face-side*.089f,1.52f,zp),Vector3.forward*.73f,Vector3.up*1.15f,z%2==0);
            }
        }
    }

    void RefreshLamp(Light light, Material post, Material casing, Material rust, Material cold, Material warm) {
        var root=light.transform.parent;
        if(!root) return;
        var bulb=root.Find("Bombilla");
        var isWarm=root.position.x>17 && root.position.x<26;
        var glass=(isWarm?warm:cold) ?? MaterialOf(bulb);
        foreach(var name in new[]{"Poste","Brazo","Bombilla"}) {
            var item=root.Find(name);
            if(item && item.TryGetComponent<Renderer>(out var old)) old.enabled=false;
        }

        Vector3 L(float y,float z=0)=>transform.InverseTransformPoint(root.TransformPoint(new Vector3(0,y,z)));
        var plateAxis=transform.InverseTransformDirection(root.up);
        // Round flange, fastener band, tapered steel column and a continuous swan neck.
        For(rust).Pipe(new[]{L(.205f),L(.255f),L(.32f),L(.60f)},new[]{.17f,.17f,.112f,.087f},12);
        For(casing).Pipe(new[]{L(.56f),L(.62f),L(.68f)},new[]{.09f,.093f,.079f},12);
        For(post).Pipe(new[]{L(.62f),L(1.20f),L(3.75f),L(4.60f)},new[]{.080f,.075f,.059f,.051f},12);
        var curve=new Vector3[12]; var radii=new float[12];
        for (int j=0;j<curve.Length;j++) {
            float t=(float)j/(curve.Length-1), a=t*Mathf.PI*.5f;
            curve[j]=L(4.60f+.82f*Mathf.Sin(a),.92f*(1-Mathf.Cos(a)));
            radii[j]=Mathf.Lerp(.052f,.037f,t);
        }
        For(post).Pipe(curve,radii,10);
        For(post).Pipe(new[]{L(5.42f,.90f),L(5.42f,1.29f)},new[]{.038f,.035f},10);
        var rim=L(5.39f,1.38f);
        For(casing).Pipe(new[]{rim+plateAxis*.125f,rim+plateAxis*.093f,rim+plateAxis*.055f,rim+plateAxis*.012f},
            new[]{.059f,.161f,.221f,.218f},18,1.27f);
        if(glass) For(glass).Pipe(new[]{rim+plateAxis*.011f,rim-plateAxis*.007f,rim-plateAxis*.014f},
            new[]{.190f,.199f,.177f},18,1.26f);
        light.type=LightType.Spot;
        light.transform.localPosition=new Vector3(0,5.28f,1.38f);
        light.transform.localRotation=Quaternion.Euler(74,0,0);
        light.color=isWarm ? new Color(.90f,.76f,.51f) : new Color(.88f,.96f,.86f);
        light.intensity=isWarm?10f:13.5f;
        light.range=14.5f;
        light.spotAngle=108f;
        light.innerSpotAngle=49f;
    }

    Material MakeLampLens(Color color) {
        var shader=Resources.Load<Shader>("Street/Weathering");
        if(!shader || !shader.isSupported) return null;
        var m=Keep(new Material(shader) { name="Cristal iluminado" });
        m.SetTexture("_BaseMap",Texture2D.whiteTexture);
        m.SetColor("_Tint",color);
        return m;
    }

    Material MakeStains() {
        var shader=Resources.Load<Shader>("Street/Weathering");
        if(!shader || !shader.isSupported) return null;
        const int n=128;
        var texture=Keep(new Texture2D(n,n,TextureFormat.RGBA32,true));
        texture.wrapMode=TextureWrapMode.Clamp; texture.filterMode=FilterMode.Trilinear;
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
            float u=(x+.5f)/n, v=(y+.5f)/n;
            float edge=Mathf.Clamp01(Mathf.Min(u,1-u)*10)*Mathf.Clamp01(Mathf.Min(v,1-v)*13);
            float runoff=Mathf.PerlinNoise(u*16.4f, 8.7f+v*2.1f);
            float crust=Mathf.PerlinNoise(12+u*34f,v*38f);
            float scale=Mathf.Clamp01((runoff-.36f)*1.63f);
            float alpha=edge*scale*(.48f+crust*.52f);
            pixels[y*n+x]=new Color32(39,46,34,(byte)(alpha*139));
        }
        texture.SetPixels32(pixels); texture.Apply(true,true);
        var m=Keep(new Material(shader) { name="Humedad y escurridos" });
        m.SetTexture("_BaseMap",texture);
        return m;
    }


    void DressLivedInStreet(Transform city,Material pavement,Material iron,Material rust) {
        var panel=Clone(iron,new Color(.18f,.256f,.241f),.42f);
        var rubber=Clone(iron,new Color(.098f,.103f,.095f),.23f);
        var rims=Clone(iron,new Color(.34f,.36f,.337f),.45f);
        var pale=Clone(rust,new Color(.48f,.45f,.296f),.44f);

        foreach(Transform t in city) {
            if(t.name!="Coche aparcado" || !t.TryGetComponent<MeshRenderer>(out var old)) continue;
            old.enabled=false;
            var p=transform.InverseTransformPoint(t.position);
            var center=new Vector3(p.x,.005f,p.z);
            // The existing upright taxi keeps its appearance. The second block becomes an unlit rolled wreck.
            bool mounted=MountRustyTaxi(center,iron,p.x>=0f);
            if(t.TryGetComponent<BoxCollider>(out var collider)) {
                if(!mounted) collider.enabled=false;
                else if(p.x<0f) collider.size*=1.20f;
            }
        }

        // One service lamp lights the depot wall at a grazing angle, leaving the far blocks in silhouette.
        var dock=new GameObject("Luz tenue / muelle de carga").AddComponent<Light>();
        dock.transform.SetParent(transform,false);
        dock.transform.localPosition=new Vector3(-25.0f,4.7f,-4.45f);
        dock.transform.localRotation=Quaternion.LookRotation(new Vector3(.73f,-.69f,-.69f));
        dock.type=LightType.Spot; dock.color=new Color(.84f,.91f,.77f);
        dock.intensity=16f; dock.range=12f; dock.spotAngle=105f; dock.innerSpotAngle=56f;
        dock.shadows=LightShadows.None;

        // Utility service runs share the buildings' construction: drains, vent grilles, loading bumpers.
        foreach(float x in new[]{-25.8f,-20.2f,-11.8f,6.1f,26.5f}) {
            float face=(x==-20.2f||x==6.1f)?6.34f:-6.30f;
            float n=face>0?-1:1;
            var outlet=new Vector3(x,.30f,face);
            For(iron).Pipe(new[]{outlet+new Vector3(0,0,n*.18f),outlet+Vector3.up*.25f,
                outlet+Vector3.up*3.83f,outlet+new Vector3(.32f,4.14f,-n*.20f)},
                new[]{.08f,.087f,.09f,.11f},9);
            for(int i=0;i<3;i++)
                Beam(rims,outlet+new Vector3(0,.55f+i*1.17f,-n*.025f),new Vector3(.23f,.052f,.22f));
        }
        foreach(float x in new[]{-26.8f,-6.2f,19.7f}) {
            float z=x<-9?-6.13f:6.12f, n=z>0?-1:1;
            var p=new Vector3(x,2.88f,z);
            Beam(rust,p,new Vector3(1.20f,.68f,.33f));
            Beam(panel,p+Vector3.forward*(n*.18f),new Vector3(1.05f,.53f,.041f));
            for(int i=0;i<6;i++)
                Beam(rims,p+new Vector3(0,-.23f+.087f*i,n*.215f),new Vector3(.91f,.019f,.033f));
            For(iron).Pipe(new[]{p+new Vector3(.41f,-.28f,0),p+new Vector3(.41f,-1.16f,0),
                p+new Vector3(.79f,-1.38f,-n*.16f)},new[]{.031f,.031f,.028f},7);
        }
        // Small groups along the loading doors, not in the player's clear lane.
        foreach(var p in new[]{new Vector3(-23f,.20f,-6.15f),new Vector3(-7.2f,.20f,6.13f),new Vector3(23.4f,.20f,6.18f)}) {
            var z=p.z>0?-1f:1f;
            Beam(panel,p+new Vector3(0,.44f,0),new Vector3(1.08f,.81f,.54f));
            Beam(rust,p+new Vector3(0,.86f,0),new Vector3(1.14f,.095f,.61f));
            for(int i=-1;i<=1;i++)
                Beam(rims,p+new Vector3(i*.30f,.47f,z*.276f),new Vector3(.032f,.62f,.026f));
            for(int i=-1;i<=1;i+=2) {
                var b=p+new Vector3(i*.83f,0,z*.23f);
                For(pale).Pipe(new[]{b,b+Vector3.up*.71f,b+Vector3.up*.76f},new[]{.053f,.053f,.030f},9);
            }
        }
        foreach(float x in new[]{-29f,-10f,19f}) {
            var pts=new Vector3[9];
            var radii=new float[9];
            for(int i=0;i<9;i++) {
                float t=i/8f, sag=Mathf.Sin(t*Mathf.PI);
                pts[i]=new Vector3(x+.64f*t,6.85f-1.28f*sag,Mathf.Lerp(-6.58f,6.58f,t));
                radii[i]=.021f;
            }
            For(rubber).Pipe(pts,radii,6);
        }
        Puddle(pavement,-21.8f,-2.65f,4.75f,.91f);
        Puddle(pavement,-27.4f,1.83f,2.64f,.65f);
    }


    bool MountRustyTaxi(Vector3 center,Material streetMetal,bool overturned) {
        const string folder="Street/Taxi/";
        var prefab=Resources.Load<GameObject>(folder+"TaxiOxidado");
        var color=Resources.Load<Texture2D>(folder+"TaxiOxidadoColor");
        if(!prefab || !color) return false;

        var holder=new GameObject(overturned?"Auto oxidado volcado":"Taxi oxidado (modelo descargado)");
        holder.transform.SetParent(transform,false);
        holder.transform.localPosition=center;
        var model=Instantiate(prefab,holder.transform,false);
        var parts=model.GetComponentsInChildren<MeshRenderer>();
        if(parts.Length==0) { holder.SetActive(false); return false; }

        if(!overturned) {
            holder.transform.localScale *= 1.20f;
            var floor=parts[0].bounds;
            for(int i=1;i<parts.Length;i++) floor.Encapsulate(parts[i].bounds);
            holder.transform.position+=Vector3.up*(transform.TransformPoint(center).y-floor.min.y);
        }
        if(overturned) {
            // Roll about the car's long axis, then yaw slightly. Exact inversion means the
            // renderer's lowest point in Y is the actual roof/roof-sign, not an AABB corner.
            holder.transform.localRotation=Quaternion.Euler(0,-7f,0)*Quaternion.AngleAxis(180f,Vector3.right);
            holder.transform.localScale=Vector3.one*.92f;
            var floor=parts[0].bounds;
            for(int i=1;i<parts.Length;i++) floor.Encapsulate(parts[i].bounds);
            holder.transform.position+=Vector3.up*(transform.TransformPoint(center).y+.004f-floor.min.y);
        }

        var surface=Keep(new Material(streetMetal.shader) {name=overturned?"Auto volcado / oxido mate":"Taxi / oxido original"});
        surface.SetTexture("_BaseMap",color);
        surface.SetColor("_BaseColor",overturned?new Color(.43f,.46f,.44f):new Color(.67f,.66f,.61f));
        surface.SetFloat("_Metallic",.055f);
        surface.SetFloat("_Smoothness",overturned?.23f:.36f);
        var normal=Resources.Load<Texture2D>(folder+"TaxiOxidadoNormal");
        if(normal) {
            surface.SetTexture("_BumpMap",normal);
            surface.SetFloat("_BumpScale",.68f);
            surface.EnableKeyword("_NORMALMAP");
        }
        foreach(var part in parts) {
            var materials=part.sharedMaterials;
            for(int i=0;i<materials.Length;i++) materials[i]=surface;
            part.sharedMaterials=materials;
            part.shadowCastingMode=ShadowCastingMode.Off;
        }
        return true;
    }

    void RoadRainImpacts() {
        var shader=Resources.Load<Shader>("Street/RainImpacts");
        if(!shader || !shader.isSupported) return;
        var v=new List<Vector3>();
        var uv=new List<Vector2>();
        var seed=new List<Vector2>();
        var ids=new List<int>();
        var rand=new System.Random(12199);
        float R()=>(float)rand.NextDouble();
        foreach(var patch in new[]{
            (x:-24.7f,z:-2.55f,rx:3.85f,rz:1.05f),(x:-27f,z:1.82f,rx:2.5f,rz:.68f),
            (x:-11.9f,z:3.1f,rx:2.8f,rz:.56f),(x:-4.3f,z:-3.1f,rx:3.0f,rz:.70f),
            (x:9f,z:2.8f,rx:4.1f,rz:.88f),(x:26f,z:-2.78f,rx:5.1f,rz:.78f)}) {
            for(int i=0;i<42;i++) {
                float a=R()*Mathf.PI*2, r=Mathf.Sqrt(R()*.95f);
                var p=new Vector3(patch.x+Mathf.Cos(a)*r*patch.rx,.031f,patch.z+Mathf.Sin(a)*r*patch.rz);
                float size=.045f+R()*.087f;
                int j=v.Count;
                v.Add(p+new Vector3(-size,0,-size)); v.Add(p+new Vector3(-size,0,size));
                v.Add(p+new Vector3(size,0,size)); v.Add(p+new Vector3(size,0,-size));
                uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
                var phase=new Vector2(R(),R()); for(int k=0;k<4;k++) seed.Add(phase);
                ids.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
            }
        }
        var mesh=Keep(new Mesh{name="Microondas sobre el asfalto"});
        mesh.SetVertices(v); mesh.SetUVs(0,uv); mesh.SetUVs(1,seed); mesh.SetTriangles(ids,0);
        var go=new GameObject("Salpicaduras en los charcos");
        go.transform.SetParent(transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var draw=go.AddComponent<MeshRenderer>();
        draw.sharedMaterial=Keep(new Material(shader));
        draw.shadowCastingMode=ShadowCastingMode.Off; draw.receiveShadows=false;
    }

    void TuneRain(ParticleSystem rain) {
        var rend=rain.GetComponent<ParticleSystemRenderer>();
        var source=rend.sharedMaterial;
        var m=Keep(new Material(source) { name="Lluvia suave" });
        var streak=Mask(32,96);
        if(m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap",streak);
        if(m.HasProperty("_MainTex")) m.SetTexture("_MainTex",streak);
        rend.sharedMaterial=m;
        rend.velocityScale=.0095f; rend.lengthScale=1.25f;
        var main=rain.main;
        main.startLifetime=new ParticleSystem.MinMaxCurve(.54f,.92f);
        main.startSpeed=0;
        main.startSize=new ParticleSystem.MinMaxCurve(.010f,.029f);
        main.startColor=new ParticleSystem.MinMaxGradient(new Color(.69f,.77f,.73f,.14f),new Color(.86f,.92f,.85f,.53f));
        main.maxParticles=1000;
        var shape=rain.shape;
        shape.scale=new Vector3(20,.18f,16); shape.rotation=Vector3.zero;
        var emission=rain.emission; emission.rateOverTime=910f;
        var velocity=rain.velocityOverLifetime;
        velocity.enabled=true; velocity.space=ParticleSystemSimulationSpace.World;
        velocity.x=new ParticleSystem.MinMaxCurve(.69f,1.42f);
        velocity.y=new ParticleSystem.MinMaxCurve(-17f,-10.4f);
        velocity.z=new ParticleSystem.MinMaxCurve(-.48f,.13f);
        var follow=rain.GetComponent<FollowCamera>();
        if(follow) follow.offset=new Vector3(0,7.1f,0);
    }

    Texture2D Mask(int w,int h) {
        var t=Keep(new Texture2D(w,h,TextureFormat.RGBA32,false));
        t.wrapMode=TextureWrapMode.Clamp; t.filterMode=FilterMode.Bilinear;
        var px=new Color32[w*h];
        for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
            float u=(x+.5f)/w*2-1, v=(y+.5f)/h;
            float point=Mathf.Sin(v*Mathf.PI);
            float head=Mathf.Pow(Mathf.Clamp01(v),.82f);
            float soft=Mathf.Exp(-u*u/(.065f+.16f*head))*Mathf.Pow(point,.73f)*(.22f+.78f*head);
            px[y*w+x]=new Color32(255,255,255,(byte)(255*soft));
        }
        t.SetPixels32(px); t.Apply(false,true); return t;
    }

    void Puddle(Material mat,float x,float z,float rx,float rz) {
        const int count=15;
        var m=For(mat);
        var p=new Vector3(x,.007f,z);
        for(int i=0;i<count;i++) {
            float a=i*2*Mathf.PI/count, b=(i+1)*2*Mathf.PI/count;
            float R(int j)=>.82f+.19f*Mathf.Cos(j*2*Mathf.PI/count*4)+.07f*Mathf.Sin(j*2*Mathf.PI/count*7);
            var v=p+new Vector3(Mathf.Sin(a)*rx,0,Mathf.Cos(a)*rz)*R(i);
            var u=p+new Vector3(Mathf.Sin(b)*rx,0,Mathf.Cos(b)*rz)*R(i+1);
            m.Triangle(p,v,u);
        }
    }

    void Beam(Material mat,Vector3 p,Vector3 dims) => For(mat).Box(p,dims);
    Batch For(Material m) {
        if(!batches.TryGetValue(m,out var b)) batches[m]=b=new Batch();
        return b;
    }
    float Jitter(float amount)=>((float)random.NextDouble()*2-1)*amount;
    static Material MaterialOf(Transform t)=>t ? t.GetComponent<Renderer>()?.sharedMaterial : null;
    static Renderer FindChildRenderer(Transform t,string name) {
        foreach(var r in t.GetComponentsInChildren<Renderer>(true))
            if(r.name==name) return r;
        return null;
    }
    Material Clone(Material source,Color color,float smooth) {
        var m=Keep(new Material(source));
        if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",color);
        if(m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",smooth);
        return m;
    }
    internal T Keep<T>(T asset) where T:Object { assets.Add(asset); return asset; }
    void OnDestroy() {
        foreach(var a in assets)
            if(a) {if(Application.isPlaying) Destroy(a); else DestroyImmediate(a);}
    }

    internal sealed class Batch {
        readonly List<Vector3> p=new();
        readonly List<Vector2> uv=new();
        readonly List<int> tri=new();

        void Add(Vector3 v,Vector2 t) { p.Add(v); uv.Add(t); }
        public void Triangle(Vector3 a,Vector3 b,Vector3 c) {
            int n=p.Count;
            foreach(var v in new[]{a,b,c}) Add(v,new Vector2(v.x,v.z)*.42f);
            tri.Add(n); tri.Add(n+1); tri.Add(n+2);
        }
        void Face(Vector3 mid,Vector3 r,Vector3 u) {
            int n=p.Count;
            float x=r.magnitude*.94f, y=u.magnitude*.94f;
            Add(mid-r-u,new Vector2(0,0)); Add(mid+r-u,new Vector2(x,0));
            Add(mid+r+u,new Vector2(x,y)); Add(mid-r+u,new Vector2(0,y));
            tri.Add(n); tri.Add(n+1); tri.Add(n+2); tri.Add(n); tri.Add(n+2); tri.Add(n+3);
        }
        public void Annulus(Vector3 center,float inside,float outside,float depth) {
            const int sides=48;
            for(int i=0;i<sides;i++) {
                float a=2*Mathf.PI*i/sides,b=2*Mathf.PI*(i+1)/sides;
                var u=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                var v=new Vector3(Mathf.Sin(b),0,Mathf.Cos(b));
                var p0=center+u*inside; var p1=center+u*outside;
                var p2=center+v*inside; var p3=center+v*outside;
                if(inside>0) Triangle(p0,p1,p2);
                Triangle(p2,p1,p3);
                if(depth>0) {
                    var y=Vector3.up*depth;
                    Triangle(p1,p1-y,p3);
                    Triangle(p3,p1-y,p3-y);
                }
            }
        }
        public void Decal(Vector3 mid,Vector3 right,Vector3 up,bool flip) {
            int n=p.Count;
            float a=flip?1f:0f,b=1-a;
            Add(mid-right-up,new Vector2(a,0)); Add(mid+right-up,new Vector2(b,0));
            Add(mid+right+up,new Vector2(b,1)); Add(mid-right+up,new Vector2(a,1));
            tri.Add(n); tri.Add(n+1); tri.Add(n+2); tri.Add(n); tri.Add(n+2); tri.Add(n+3);
        }
        public void Pipe(Vector3[] points,float[] radii,int sides,float oval=1f) {
            int start=p.Count;
            float length=0;
            for(int j=0;j<points.Length;j++) {
                var axis=(points[Mathf.Min(j+1,points.Length-1)]-points[Mathf.Max(j-1,0)]).normalized;
                var a=Vector3.Cross(axis,Vector3.right).normalized;
                if(a.sqrMagnitude<.1f) a=Vector3.Cross(axis,Vector3.up).normalized;
                var b=Vector3.Cross(axis,a);
                if(j>0) length+=Vector3.Distance(points[j],points[j-1]);
                for(int k=0;k<=sides;k++) {
                    float ang=k*2*Mathf.PI/sides;
                    Add(points[j]+radii[j]*(a*Mathf.Cos(ang)*oval+b*Mathf.Sin(ang)),new Vector2((float)k/sides,length*.69f));
                    if(j==0 || k==sides) continue;
                    int x=start+(j-1)*(sides+1)+k, y=x+sides+1;
                    tri.Add(x); tri.Add(x+1); tri.Add(y);
                    tri.Add(x+1); tri.Add(y+1); tri.Add(y);
                }
            }
            int last=start+(points.Length-1)*(sides+1);
            for(int k=1;k<sides-1;k++) {
                tri.Add(start); tri.Add(start+k+1); tri.Add(start+k);
                tri.Add(last); tri.Add(last+k); tri.Add(last+k+1);
            }
        }
        public void Box(Vector3 o,Vector3 d) => Box(o,d,Quaternion.identity);
        public void Box(Vector3 o,Vector3 d,Quaternion rotation) {
            var x=rotation*Vector3.right*d.x*.5f; var y=rotation*Vector3.up*d.y*.5f; var z=rotation*Vector3.forward*d.z*.5f;
            Face(o+z,x,y); Face(o-z,-x,y); Face(o+x,-z,y);
            Face(o-x,z,y); Face(o+y,x,-z); Face(o-y,x,z);
        }
        public Mesh Make() {
            var m=new Mesh { name="Superficie urbana por material" };
            m.SetVertices(p); m.SetUVs(0,uv); m.SetTriangles(tri,0);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
    }
}
}
