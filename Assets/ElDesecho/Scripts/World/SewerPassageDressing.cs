using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public sealed class SewerPassageDressing : MonoBehaviour {
    readonly Dictionary<Material, StreetCinematic.Batch> geometry = new();
    readonly List<Object> owned = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }
    static void Loaded(Scene scene, LoadSceneMode mode) {
        if(scene.name=="P1_Alcantarilla") Install(scene);
    }

    public static SewerPassageDressing Install(Scene scene) {
        if(scene.name!="P1_Alcantarilla" || !scene.isLoaded) return null;
        foreach(var root in scene.GetRootGameObjects()) {
            var tunnels=root.transform.Find("Tuneles");
            if(!tunnels) continue;
            var prior=tunnels.GetComponentInChildren<SewerPassageDressing>(true);
            if(prior) return prior;
            var cell=tunnels.Find("Celda 3,1");
            var wall=cell ? cell.Find("Muro") : null;
            if(!wall || !wall.TryGetComponent<Renderer>(out var sample)) return null;
            var rootDressing=new GameObject("Pasadizo / fuga y hongos");
            rootDressing.transform.SetParent(tunnels,false);
            var dressing=rootDressing.AddComponent<SewerPassageDressing>();
            dressing.Build(tunnels,cell,sample.sharedMaterial);
            Lab03FactoryDressing.Install(scene);
            Lab03Sluice.Install(scene);
            return dressing;
        }
        return null;
    }

    // Smooth only the visible elbow; the authored collider and the open lane stay unchanged.
    static void SmoothTube(StreetCinematic.Batch batch, Vector3[] nodes, float[] sizes) {
        const int steps = 5;
        var path = new List<Vector3>();
        var radii = new List<float>();
        for (int i=0; i<nodes.Length-1; i++) {
            var a=nodes[Mathf.Max(0,i-1)]; var b=nodes[i];
            var c=nodes[i+1]; var d=nodes[Mathf.Min(nodes.Length-1,i+2)];
            for (int k=0; k<steps; k++) {
                float t=k/(float)steps, t2=t*t, t3=t2*t;
                path.Add(.5f*((2f*b)+(-a+c)*t+(2f*a-5f*b+4f*c-d)*t2+(-a+3f*b-3f*c+d)*t3));
                radii.Add(Mathf.Lerp(sizes[i],sizes[i+1],t));
            }
        }
        path.Add(nodes[nodes.Length-1]); radii.Add(sizes[sizes.Length-1]);
        batch.Pipe(path.ToArray(),radii.ToArray(),Application.isMobilePlatform ? 22 : 36);
    }

    void Build(Transform tunnels,Transform cell,Material brick) {
        Material metal=null, supports=null, drops=null;
        var roots=tunnels.gameObject.scene.GetRootGameObjects();
        foreach(var root in roots) {
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true)) {
                if(renderer.name=="Barrote" && !metal) metal=renderer.sharedMaterial;
                if(renderer.name=="Pasarela" && !supports) supports=renderer.sharedMaterial;
                if(renderer.name=="Goteo" && !drops) drops=renderer.sharedMaterial;
            }
        }
        var rust=Clone(metal ? metal : brick,new Color(.67f,.40f,.23f),.43f);
        var fittings=Clone(supports ? supports : brick,new Color(.33f,.38f,.34f),.57f);
        var cap=Clone(brick,new Color(.55f,.42f,.23f),.44f);
        var gills=Clone(brick,new Color(.79f,.66f,.43f),.34f);
        var stalk=Clone(brick,new Color(.42f,.46f,.27f),.35f);
        Vector3 origin=cell.localPosition;
        const float z=1.54f;

        // The burst pipe sits beside the established route. The opposite half stays open.
        var points = new[]{
            origin+new Vector3(-2.57f,.56f,2.27f),origin+new Vector3(-2.06f,.53f,2.02f),
            origin+new Vector3(-1.26f,.45f,1.66f),origin+new Vector3(-.75f,.45f,z),
            origin+new Vector3(-.26f,.47f,z),origin+new Vector3(.08f,.50f,z+.04f)};
        SmoothTube(Batch(rust),points,new[]{.29f,.29f,.31f,.29f,.29f,.27f});
        var burst=points[points.Length-1];
        var continuation=origin+new Vector3(.52f,.34f,1.85f);
        Batch(rust).Pipe(new[]{continuation,origin+new Vector3(1.48f,.25f,1.92f),origin+new Vector3(2.74f,.26f,2.18f)},
            new[]{.25f,.27f,.27f},Application.isMobilePlatform ? 22 : 36);
        foreach(var p in new[]{points[1],points[3],continuation}) {
            Batch(fittings).Pipe(new[]{p-Vector3.right*.06f,p,p+Vector3.right*.065f},new[]{.305f,.345f,.315f},Application.isMobilePlatform ? 22 : 36);
            for(int j=0;j<6;j++) {
                float a=j*Mathf.PI/3;
                Vector3 bolt=p+new Vector3(-.073f,Mathf.Cos(a)*.32f,Mathf.Sin(a)*.32f);
                Batch(fittings).Pipe(new[]{bolt,bolt-Vector3.right*.047f},new[]{.041f,.037f},6);
            }
        }
        for(int n=0;n<11;n++) {
            float a=n*Mathf.PI*2/11;
            var p=burst+new Vector3(-.025f,Mathf.Cos(a)*.235f,Mathf.Sin(a)*.235f);
            Batch(rust).Pipe(new[]{p,p+new Vector3(.065f+(n%3)*.062f,Mathf.Cos(a)*.045f,Mathf.Sin(a)*.05f)},
                new[]{.060f,.017f},5);
        }
        var obstacle=NewChild("Tuberia baja deformada",origin+new Vector3(-1.05f,.32f,1.72f));
        obstacle.AddComponent<BoxCollider>().size=new Vector3(2.30f,.66f,1.25f);

        var flooded=NewChild("Fuga / agua profunda",origin+new Vector3(.39f,.47f,.98f));
        var trigger=flooded.AddComponent<BoxCollider>();
        trigger.size=new Vector3(2.49f,1.0f,2.44f); trigger.isTrigger=true;
        var effect=flooded.AddComponent<NoiseZone>();
        effect.label="Agua bajo la fuga";
        effect.speedMultiplier=.73f; effect.noiseMultiplier=1.74f;
        var water=cell.Find("Agua")?.GetComponent<Renderer>();
        if(water && water.sharedMaterial) {
            var wet=Clone(water.sharedMaterial,new Color(.19f,.31f,.19f),.94f);
            Batch(wet).Annulus(origin+new Vector3(.32f,.134f,1.07f),0,1.06f,0);
            Batch(wet).Annulus(origin+new Vector3(-.53f,.136f,.74f),0,.67f,0);
        }
        if(drops) Leak(burst,drops);
        LowMist(tunnels);
        SewerTrafficSigns.InstallSewer(transform,cell);
        var timber=SurvivalMaterial(brick,new Color(.54f,.38f,.23f),.21f,true);
        var exposed=SurvivalMaterial(brick,new Color(.78f,.61f,.41f),.15f,true);
        var canvas=SurvivalMaterial(brick,new Color(.47f,.48f,.29f),.24f,false);
        SurvivalTraces(origin,timber,exposed,fittings,canvas,stalk);

        // Keep the procedural fallback only if no original scan can be loaded.
        if(!SewerPlantLife.Install(transform,tunnels)) {
            Shelf(tunnels.Find("Celda 2,1"),Vector3.back,-.62f,cap,gills,stalk,12);
            Shelf(cell,Vector3.back,.82f,cap,gills,stalk,31);
            Shelf(tunnels.Find("Celda 4,1"),Vector3.forward,.71f,cap,gills,stalk,87);
            Shelf(tunnels.Find("Celda 5,2"),Vector3.right,.42f,cap,gills,stalk,45);
        }

        var glow=NewChild("Rebote tenue de la fuga",origin+new Vector3(.05f,1.92f,1.88f)).AddComponent<Light>();
        glow.type=LightType.Point; glow.range=5.15f; glow.intensity=.92f;
        glow.color=new Color(.93f,.73f,.45f); glow.shadows=LightShadows.None;

        foreach(var pair in geometry) {
            var part=NewChild(pair.Key.name,Vector3.zero);
            var mesh=pair.Value.Make(); owned.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=part.AddComponent<MeshRenderer>();
            r.sharedMaterial=pair.Key; r.shadowCastingMode=ShadowCastingMode.Off;
        }
        geometry.Clear();
    }




    void LowMist(Transform tunnels) {
        var shader=Resources.Load<Shader>("Street/LowMist");
        if(!shader) return;
        var mat=new Material(shader) {name="Neblina tenue de alcantarilla"};
        var texture=StreetNight.CreateMistTexture();
        owned.Add(mat); owned.Add(texture);
        mat.SetTexture("_BaseMap",texture);
        mat.SetVector("_FogTone",new Vector4(.17f,.27f,.23f,.18f));
        mat.SetVector("_NearFade",new Vector4(1.25f,4.65f,0,0));
        var fog=new StreetCinematic.Batch();
        var straight=new[]{"Celda 1,1","Celda 2,1","Celda 3,1","Celda 4,1"};
        for(int i=0;i<straight.Length;i++) {
            var cell=tunnels.Find(straight[i]);
            if(!cell) continue;
            var center=cell.localPosition+new Vector3(i%2==0 ? 1.28f : .51f,.55f,.19f);
            fog.Decal(center,new Vector3(.29f*(i%2==0 ? 1f : -1f),0,2.05f),Vector3.up*.39f,i%2==0);
            if(i==2)
                fog.Decal(center+new Vector3(1.36f,-.05f,.47f),new Vector3(-.41f,0,1.73f),Vector3.up*.34f,false);
        }
        var bend=tunnels.Find("Celda 5,2");
        if(bend)
            fog.Decal(bend.localPosition+new Vector3(.15f,.55f,.92f),new Vector3(1.94f,0,.22f),Vector3.up*.39f,false);
        var g=NewChild("Neblina tenue sobre el agua",Vector3.zero);
        var mesh=fog.Make(); owned.Add(mesh);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;
        var draw=g.AddComponent<MeshRenderer>();
        draw.sharedMaterial=mat; draw.shadowCastingMode=ShadowCastingMode.Off; draw.receiveShadows=false;
        draw.lightProbeUsage=LightProbeUsage.Off; draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }

    Material SurvivalMaterial(Material source,Color tone,float smoothness,bool wood) {
        var mat=Clone(source,tone,smoothness);
        var tex=new Texture2D(128,64,TextureFormat.RGBA32,true) {
            name=wood ? "Veta de madera humeda" : "Trama de lona", filterMode=FilterMode.Trilinear
        };
        var pixels=new Color32[128*64];
        for(int y=0;y<64;y++) for(int x=0;x<128;x++) {
            float u=x/128f,v=y/64f;
            float uneven=Mathf.PerlinNoise(u*3.4f,v*3.2f)*.085f;
            float grain=Mathf.PerlinNoise(u*2.1f,(v+uneven)*48);
            float toneValue=wood ? .49f+grain*.41f+Mathf.PerlinNoise(u*7,v*8)*.09f
                : .65f+Mathf.PerlinNoise(u*10,v*11)*.25f+((x+y)%2)*.065f;
            byte level=(byte)(Mathf.Clamp01(toneValue)*255);
            pixels[x+y*128]=new Color32(level,level,level,255);
        }
        tex.SetPixels32(pixels); tex.Apply(true,true);
        owned.Add(tex);
        mat.SetTexture("_BaseMap",tex);
        mat.SetTextureScale("_BaseMap",wood ? new Vector2(.94f,4.0f) : new Vector2(4f,4f));
        mat.SetFloat("_BumpScale",0);
        mat.SetFloat("_Metallic",0);
        mat.DisableKeyword("_NORMALMAP");
        mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        mat.DisableKeyword("_OCCLUSIONMAP");
        return mat;
    }

    void SurvivalTraces(Vector3 origin,Material timber,Material exposed,Material iron,Material canvas,Material straps) {
        // Broken end of an improvised barricade, confined to the already obstructed side.
        var a=origin+new Vector3(-1.33f,.25f,1.94f);
        var b=origin+new Vector3(-1.10f,1.46f,1.82f);
        var c=origin+new Vector3(.67f,.43f,2.04f);
        var d=origin+new Vector3(.40f,1.14f,1.84f);
        Board(timber,a,b,.145f,.13f);
        Board(timber,c,d,.12f,.115f);
        var upper=origin+new Vector3(-1.52f,1.21f,1.78f);
        var broken=origin+new Vector3(.51f,1.01f,1.72f);
        Board(timber,upper,broken,.205f,.105f);
        Board(timber,upper+new Vector3(.04f,-.48f,.09f),broken+new Vector3(-.30f,-.31f,.11f),.18f,.09f);
        Board(iron,a+Vector3.up*.05f,d-Vector3.up*.14f,.065f,.065f);

        for(int i=0;i<5;i++) {
            var start=broken+new Vector3(-.012f,-.075f+i*.034f,-.038f+(i%2)*.045f);
            Board(exposed,start,start+new Vector3(.065f+(i%3)*.051f,-.034f+(i%2)*.065f,.02f),.025f,.04f);
        }
        foreach(float k in new[]{.21f,.76f}) for(int i=0;i<2;i++) {
            var nail=Vector3.Lerp(upper,broken,k)+new Vector3(0,-.043f+i*.085f,-.061f);
            Batch(iron).Pipe(new[]{nail,nail-Vector3.forward*.025f},new[]{.027f,.023f},6);
        }
        // Deep scrape tracks on the boards and splinters pulled down toward the water.
        for(int i=0;i<4;i++) {
            var start=Vector3.Lerp(upper,broken,.45f+.037f*i)+new Vector3(0,.076f,-.058f);
            Board(exposed,start,start+new Vector3(.10f,-.125f,-.011f),.012f,.014f);
        }
        for(int i=0;i<5;i++) {
            var p=origin+new Vector3(-.76f+i*.22f,.17f+(i%2)*.016f,1.56f-(i%3)*.16f);
            Board(i%2==0 ? exposed : timber,p,p+new Vector3(.19f-(i%3)*.047f,.01f,-.19f+(i%2)*.28f),.032f,.042f);
        }

        // Discarded canvas bag with a flap and two loose straps tells who was here without exposition.
        var bag=origin+new Vector3(1.34f,.26f,1.68f);
        var lean=Quaternion.Euler(11f,-25f,-9f);
        Batch(canvas).Box(bag,new Vector3(.40f,.30f,.29f),lean);
        Batch(canvas).Box(bag+new Vector3(.00f,.092f,-.12f),new Vector3(.42f,.155f,.10f),lean);
        for(int i=-1;i<=1;i+=2) {
            var start=bag+new Vector3(i*.112f,.11f,-.189f);
            Board(straps,start,start+new Vector3(-.02f,-.22f,.018f),.043f,.024f);
            Board(straps,start+new Vector3(-.02f,-.21f,.018f),start+new Vector3(i*.12f,-.11f,-.28f),.039f,.018f);
        }

        var barrier=NewChild("Barricada de supervivientes",Vector3.Lerp(upper,broken,.5f)-Vector3.up*.15f);
        barrier.transform.localRotation=Quaternion.FromToRotation(Vector3.right,broken-upper);
        barrier.AddComponent<BoxCollider>().size=new Vector3(Vector3.Distance(upper,broken),.56f,.17f);
    }

    void Board(Material material,Vector3 a,Vector3 b,float width,float thickness) {
        var direction=b-a;
        Batch(material).Box((a+b)*.5f,new Vector3(direction.magnitude,width,thickness),
            Quaternion.FromToRotation(Vector3.right,direction));
    }

    void Shelf(Transform cell,Vector3 inward,float along,Material cap,Material gills,Material stalk,int seed) {
        if(!cell) return;
        var rng=new System.Random(seed);
        var tangent=Vector3.Cross(Vector3.up,inward);
        var side=cell.localPosition-inward*2.34f+tangent*along;
        for(int j=0;j<7;j++) {
            float v=j/6f, size=.22f+(float)rng.NextDouble()*.27f;
            var p=side+Vector3.up*(.31f+v*1.49f)+tangent*((float)rng.NextDouble()-.5f)*1.65f;
            var center=p+inward*(size*.39f);
            Batch(stalk).Pipe(new[]{p-inward*.065f-Vector3.up*.055f,center},new[]{size*.37f,size*.30f},9);
            Batch(gills).Pipe(new[]{center-Vector3.up*.018f,center+Vector3.up*.036f+inward*.044f},
                new[]{size*.78f,size},13,.66f);
            Batch(cap).Pipe(new[]{center+Vector3.up*.035f+inward*.04f,center+Vector3.up*(size*.26f),center+Vector3.up*(size*.36f)-inward*.08f},
                new[]{size,size*.81f,size*.41f},13,.68f);
        }
    }

    void Leak(Vector3 at,Material spray) {
        var g=NewChild("Goteo de la tuberia",at+Vector3.up*.08f+Vector3.right*.08f);
        var ps=g.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;
        main.loop=true; main.startLifetime=new ParticleSystem.MinMaxCurve(.29f,.47f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(.6f,1.25f);
        main.startSize=new ParticleSystem.MinMaxCurve(.014f,.037f);
        main.gravityModifier=.82f; main.maxParticles=34;
        var emission=ps.emission; emission.rateOverTime=59f;
        var shape=ps.shape; shape.shapeType=ParticleSystemShapeType.Cone; shape.angle=17;
        shape.radius=.082f; shape.rotation=new Vector3(73,0,0);
        var renderer=g.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial=spray; renderer.renderMode=ParticleSystemRenderMode.Stretch;
        renderer.lengthScale=1.85f; renderer.velocityScale=.025f;
        if(Application.isPlaying) ps.Play();
    }

    GameObject NewChild(string label,Vector3 pos) {
        var g=new GameObject(label); g.transform.SetParent(transform,false); g.transform.localPosition=pos; return g;
    }
    Material Clone(Material source,Color tone,float rough) {
        var m=new Material(source) {name="Detalle de alcantarilla "+geometry.Count+"-"+owned.Count};
        m.SetColor("_BaseColor",tone); m.SetFloat("_Smoothness",rough);
        owned.Add(m); return m;
    }
    StreetCinematic.Batch Batch(Material material) {
        if(!geometry.TryGetValue(material,out var b)) geometry[material]=b=new StreetCinematic.Batch();
        return b;
    }
    void OnDestroy() {
        foreach(var asset in owned)
            if(asset) {if(Application.isPlaying) Destroy(asset); else DestroyImmediate(asset);}
    }
}
}
