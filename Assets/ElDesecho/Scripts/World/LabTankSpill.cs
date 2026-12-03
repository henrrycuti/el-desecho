using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class LabTankSpill : MonoBehaviour {
    public const string DisplayName = "Derrame luminoso del tanque";
    readonly List<Mesh> meshes = new();
    Material wet, spill, glint, rippleMaterial;
    const float Step = 1f/60f, LiquidGravity = 6.5f, ContactHeight = .011f;
    const int StreamSides = 10;
    static readonly float[] StreamRadii={.009f,.023f,.020f,.017f,.018f,.013f,.015f,.020f,.010f};
    readonly Bead[] beads=new Bead[8], spray=new Bead[12];
    readonly Wave[] waves=new Wave[5];
    Mesh flowing;
    Vector3[] dripPath, streamVertices;
    Vector3 side, forward;
    MaterialPropertyBlock fade;
    Light bounce;
    float accumulator, time, nextDrop;
    int beadCursor, sprayCursor, waveCursor;
    public int ImpactCount { get; private set; }
    public Vector3 LastImpactLocal { get; private set; }
    public int ActiveRipples {
        get { int count=0; foreach(var w in waves) if(w!=null && w.draw.enabled) count++; return count; }
    }
    public int ActiveSplashDrops {
        get { int count=0; foreach(var b in spray) if(b!=null && b.draw.enabled) count++; return count; }
    }

    sealed class Bead {
        public MeshRenderer draw;
        public Vector3 pos,velocity;
        public float size;
    }
    sealed class Wave {
        public MeshRenderer draw;
        public float age, impulse;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Subscribe() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
    static void Loaded(Scene s, LoadSceneMode _) => Install(s);

    public static LabTankSpill Install(Scene scene) {
        if (scene.name != "C1_Laboratorio" || !scene.isLoaded) return null;
        foreach (var root in scene.GetRootGameObjects()) {
            var tank = root.transform.Find("Laboratorio principal/Tanque de contencion roto");
            var evidence = root.transform.Find("Pruebas");
            if (!tank || !evidence) continue;
            var installed = tank.Find(DisplayName);
            if (installed) return installed.GetComponent<LabTankSpill>();
            var back = tank.Find("Charco verde");
            Transform front = null;
            foreach (Transform spot in evidence) {
                front = spot.Find("Fuga verde");
                if (front) break;
            }
            if (!back || !front || !back.TryGetComponent<Renderer>(out var backDraw)
                || !front.TryGetComponent<Renderer>(out var frontDraw)) continue;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return null;

            var rig = new GameObject(DisplayName).AddComponent<LabTankSpill>();
            rig.transform.SetParent(tank, false);
            var near = tank.InverseTransformPoint(front.position);
            rig.Build(shader, back.localPosition, near);
            backDraw.enabled = false;
            frontDraw.enabled = false;
            return rig;
        }
        return null;
    }

    void Build(Shader shader, Vector3 back, Vector3 near) {
        wet = Fluid(shader, "Borde de liquido humedo", new Color(.026f,.061f,.028f), new Color(.008f,.030f,.007f), .93f);
        spill = Fluid(shader, "Contenido verde luminoso", new Color(.035f,.17f,.041f), new Color(.027f,.21f,.014f), .90f);
        glint = Fluid(shader, "Goteo verde brillante", new Color(.11f,.45f,.045f), new Color(.12f,.87f,.045f), .96f);
        back.y = .0025f; near.y = .0025f;
        Flat("Charco irregular al fondo", back, new Vector2(.83f,.53f), .34f, 1.3f, wet);
        Flat("Menisco irregular al fondo", back + new Vector3(-.05f,.002f,.023f), new Vector2(.64f,.42f), .5f, 2.6f, spill);
        Flat("Charco irregular bajo la fuga", near, new Vector2(.60f,.50f), -.55f, .6f, wet);
        Flat("Menisco verde cerca del tanque", near + new Vector3(-.04f,.002f,.02f), new Vector2(.46f,.38f), -.65f, 1.7f, spill);

        var fwd = new Vector3(near.x,0,near.z).normalized;
        forward=fwd; side=Vector3.Cross(Vector3.up,fwd);
        Vector3 Point(float radius, float height, float offset) => fwd*radius + side*offset + Vector3.up*height;
        dripPath = new[] {
            Point(.845f,.60f,0), Point(.854f,.55f,.008f), Point(.862f,.49f,.020f),
            Point(.883f,.41f,.030f), Point(.913f,.28f,.037f), Point(.925f,.16f,.055f),
            Point(.944f,.05f,.068f), Point(.983f,.014f,.089f), Point(1.025f,.011f,.092f)
        };
        BuildStream();
        var branch = new[]{ Point(.860f,.50f,.009f), Point(.880f,.40f,-.025f), Point(.908f,.34f,-.043f), Point(.917f,.22f,-.048f), Point(.929f,.079f,-.071f), Point(.978f,.011f,-.076f) };
        Tube("Hilo fino de liquido", branch, new[]{.006f,.011f,.009f,.006f,.007f,.010f}, glint);
        Tube("Traza verde sobre las baldosas", new[]{
            Point(.963f,.005f,.040f), Point(1.027f,.006f,.080f), Point(1.107f,.006f,.112f), Point(1.174f,.006f,.096f),
            Point(1.276f,.006f,.063f), Point(1.355f,.006f,.077f), Point(1.470f,.005f,.123f), Point(1.551f,.005f,.116f)
        }, new[]{.067f,.058f,.072f,.048f,.054f,.037f,.023f,.003f}, spill,.10f);
        Tube("Brillo curvo donde cae el liquido", new[] {
            Point(.971f,.012f,.092f), Point(1.020f,.012f,.113f), Point(1.083f,.012f,.127f), Point(1.136f,.012f,.112f), Point(1.208f,.012f,.086f)
        },new[]{.018f,.016f,.015f,.010f,.001f},glint,.20f);
        // An uneven secondary rivulet joins the other existing puddle around the tank base.
        Tube("Meandro junto al anillo del tanque", new[] {
            Point(.926f,.005f,.07f), Point(.970f,.005f,.31f),
            new Vector3(-.75f,.005f,-.70f), new Vector3(-.98f,.005f,-.31f),
            new Vector3(-1.05f,.005f,.03f), new Vector3(-1.00f,.005f,.34f), back + Vector3.up*.003f
        }, new[]{.047f,.036f,.039f,.058f,.042f,.061f,.082f},wet,.075f);

        // Small detached splashes, kept shallow and varied instead of circular cutouts.
        for(int i=0;i<8;i++) {
            float a=i*2.39996f, d=.32f+.035f*i;
            var at=near+new Vector3(Mathf.Cos(a)*d,.001f,Mathf.Sin(a)*d*.88f);
            Flat("Salpicadura", at, new Vector2(.030f+.006f*(i%4),.017f+.004f*(i%3)),a+.25f,a, i%3==0 ? glint : spill, 16);
        }

        BuildMotion(shader,Point(1.02f,.24f,.05f));
        Advance(.075f);
    }

    void Update() => Advance(Time.deltaTime);

    // Local-only VFX. Fixed time steps separate simulation from preview frame rate.
    public void Advance(float duration) {
        if(!flowing || duration<=0 || float.IsNaN(duration) || float.IsInfinity(duration)) return;
        accumulator+=Mathf.Min(duration,.50f);
        while(accumulator>=Step) {
            StepLiquid();
            accumulator-=Step;
        }
        UpdateStream();
        if(bounce) bounce.intensity=.53f+ActiveRipples*.075f;
    }

    void BuildStream() {
        int rings=dripPath.Length, stride=StreamSides+1;
        streamVertices=new Vector3[rings*stride];
        var tri=new int[(rings-1)*StreamSides*6];
        int t=0;
        for(int j=0;j<rings-1;j++) for(int k=0;k<StreamSides;k++) {
            int x=j*stride+k,y=x+stride;
            tri[t++]=x;tri[t++]=x+1;tri[t++]=y;
            tri[t++]=x+1;tri[t++]=y+1;tri[t++]=y;
        }
        flowing=new Mesh{name="Flujo continuo con tension superficial"};
        flowing.MarkDynamic();
        UpdateStreamVertices();
        flowing.vertices=streamVertices;flowing.triangles=tri;
        flowing.RecalculateNormals();
        // Safe local bound covering the maximum flex; no recalculation each frame.
        flowing.bounds=new Bounds((dripPath[0]+dripPath[^1])*.5f, new Vector3(.48f,.72f,.48f));
        meshes.Add(flowing);Draw("Reguero que chorrea del tanque",flowing,spill);
    }
    void UpdateStream() {
        UpdateStreamVertices();
        flowing.SetVertices(streamVertices,0,streamVertices.Length,MeshUpdateFlags.DontRecalculateBounds);
        flowing.RecalculateNormals(MeshUpdateFlags.DontRecalculateBounds);
    }
    void UpdateStreamVertices() {
        int count=dripPath.Length, stride=StreamSides+1;
        for(int j=0;j<count;j++) {
            var center=dripPath[j];
            var axis=(dripPath[Mathf.Min(j+1,count-1)]-dripPath[Mathf.Max(0,j-1)]).normalized;
            var a=Vector3.Cross(axis,Vector3.right).normalized;
            if(a.sqrMagnitude<.1f) a=Vector3.Cross(axis,Vector3.forward).normalized;
            var b=Vector3.Cross(axis,a);
            float u=(float)j/(count-1);
            float swell=Mathf.Sin(time*11f-u*10f);
            float taper=Mathf.Sin(Mathf.PI*u);
            center+=side*(swell*.021f*taper)+forward*(Mathf.Sin(time*9f-u*7f)*.014f*taper);
            float radius=StreamRadii[j]*(1+.33f*swell*taper);
            for(int k=0;k<=StreamSides;k++) {
                float angle=k*2*Mathf.PI/StreamSides;
                streamVertices[j*stride+k]=center+(a*Mathf.Cos(angle)+b*Mathf.Sin(angle))*radius;
            }
        }
    }
    void BuildMotion(Shader shader,Vector3 lightPosition) {
        var b=new StreetCinematic.Batch();
        b.Pipe(new[]{new Vector3(0,-.018f,0),Vector3.zero,new Vector3(0,.024f,0)},new[]{.001f,.011f,.001f},8);
        var beadMesh=b.Make();beadMesh.name="Gota alargada";meshes.Add(beadMesh);
        for(int i=0;i<beads.Length;i++) beads[i]=ReserveBead("Gota separada "+i,beadMesh);
        for(int i=0;i<spray.Length;i++) spray[i]=ReserveBead("Microgota de impacto "+i,beadMesh);
        fade=new MaterialPropertyBlock();
        rippleMaterial=Fluid(shader,"Onda superficial translúcida",new Color(.077f,.32f,.036f,.6f),new Color(.09f,.48f,.04f),.96f);
        rippleMaterial.SetFloat("_Surface",1);
        rippleMaterial.SetFloat("_ZWrite",0);
        rippleMaterial.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        rippleMaterial.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        rippleMaterial.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
        rippleMaterial.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
        rippleMaterial.SetOverrideTag("RenderType","Transparent");
        rippleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        rippleMaterial.renderQueue=(int)RenderQueue.Transparent;
        var ring=RippleMesh();
        for(int i=0;i<waves.Length;i++) {
            var renderer=Draw("Onda expansiva "+i,ring,rippleMaterial).GetComponent<MeshRenderer>();
            renderer.enabled=false;
            waves[i]=new Wave{draw=renderer};
        }
        bounce=new GameObject("Reflejo verde local sobre las baldosas").AddComponent<Light>();
        bounce.transform.SetParent(transform,false);
        bounce.transform.localPosition=lightPosition;
        bounce.type=LightType.Point;bounce.color=new Color(.30f,1f,.13f);
        bounce.range=1.35f;bounce.intensity=.65f;bounce.shadows=LightShadows.None;
    }
    Bead ReserveBead(string title,Mesh geometry) {
        var r=Draw(title,geometry,glint).GetComponent<MeshRenderer>();
        r.enabled=false;
        return new Bead{draw=r};
    }
    Mesh RippleMesh() {
        var batch=new StreetCinematic.Batch();
        const int samples=36;
        for(int i=0;i<samples;i++) {
            float a=i*2*Mathf.PI/samples,b=(i+1)*2*Mathf.PI/samples;
            Vector3 Shape(float x) => new Vector3(Mathf.Cos(x),0,Mathf.Sin(x)*.82f)*(1+.046f*Mathf.Sin(5*x)+.039f*Mathf.Sin(3*x));
            var v=Shape(a);var w=Shape(b);
            batch.Triangle(v*.86f,w,v);
            batch.Triangle(v*.86f,w*.86f,w);
        }
        var m=batch.Make();m.name="Onda irregular de impacto";meshes.Add(m);return m;
    }
    void StepLiquid() {
        time+=Step;
        if(time>=nextDrop) {
            int i=beadCursor++%beads.Length;
            float offset=Mathf.Sin(beadCursor*2.39996f);
            var pos=dripPath[3]+side*(.05f+offset*.026f)+forward*.032f;
            var velocity=Vector3.down*(.06f+.09f*Mathf.Abs(offset))+forward*(.23f+offset*.044f)+side*offset*.075f;
            Activate(beads[i],pos,velocity,1.12f+.18f*offset);
            nextDrop=time+.28f+.055f*offset;
        }
        foreach(var b in beads) {
            if(!b.draw.enabled) continue;
            var prev=b.pos;
            Integrate(b,LiquidGravity);
            if(b.pos.y<=ContactHeight) {
                float t=Mathf.InverseLerp(prev.y,b.pos.y,ContactHeight);
                var contact=Vector3.Lerp(prev,b.pos,t);
                ApplyImpact(contact,-b.velocity.y);
                b.draw.enabled=false;
            } else Show(b,true);
        }
        foreach(var b in spray) {
            if(!b.draw.enabled) continue;
            Integrate(b,LiquidGravity*.95f);
            if(b.pos.y<=ContactHeight && b.velocity.y<0) b.draw.enabled=false;
            else Show(b,false);
        }
        foreach(var wave in waves) {
            if(!wave.draw.enabled) continue;
            wave.age+=Step;
            if(wave.age>.63f) {wave.draw.enabled=false;continue;}
            float age=wave.age/.63f;
            float alpha=.78f*Mathf.Pow(1-age,1.45f);
            float radius=.028f+wave.impulse*.135f*Mathf.Sqrt(age);
            wave.draw.transform.localScale=new Vector3(radius,1,radius);
            fade.Clear();
            fade.SetColor("_BaseColor",new Color(.09f,.38f,.068f,alpha));
            fade.SetColor("_EmissionColor",new Color(.11f,.77f,.067f)*alpha);
            fade.SetFloat("_Smoothness",Mathf.Lerp(.96f,.63f,age));
            wave.draw.SetPropertyBlock(fade);
        }
    }
    static void Integrate(Bead b,float gravity) {
        float drag=1f/(1f+1.55f*Step);
        b.velocity=new Vector3(b.velocity.x*drag,b.velocity.y-gravity*Step,b.velocity.z*drag);
        b.pos+=b.velocity*Step;
    }
    static void Activate(Bead b,Vector3 p,Vector3 v,float size) {
        b.pos=p;b.velocity=v;b.size=size;b.draw.enabled=true;
        Show(b,true);
    }
    static void Show(Bead b,bool falling) {
        var t=b.draw.transform;t.localPosition=b.pos;
        if(b.velocity.sqrMagnitude>.001f) t.localRotation=Quaternion.FromToRotation(Vector3.up,b.velocity.normalized);
        t.localScale=new Vector3(b.size,b.size*(falling?1+.40f*b.velocity.magnitude:1),b.size);
    }
    void ApplyImpact(Vector3 p,float speed) {
        p.y=ContactHeight;LastImpactLocal=p;ImpactCount++;
        float impulse=Mathf.Clamp(speed*.80f,.55f,1.65f);
        var wave=waves[waveCursor++%waves.Length];
        wave.draw.transform.localPosition=p+Vector3.up*.006f;
        wave.age=0;wave.impulse=impulse;wave.draw.enabled=true;
        for(int i=0;i<4;i++) {
            float a=(i*.25f+ImpactCount*.38197f)*2*Mathf.PI;
            var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            Activate(spray[sprayCursor++%spray.Length],p+Vector3.up*.003f+radial*.014f,
                radial*((.36f+.075f*i)*impulse)+Vector3.up*((.62f+.055f*(i%2))*impulse),
                .35f+.076f*i);
        }
    }
    static Material Fluid(Shader shader, string name, Color color, Color glow, float smoothness) {
        var material=new Material(shader){name=name};
        material.SetColor("_BaseColor",color); material.SetColor("_EmissionColor",glow);
        material.EnableKeyword("_EMISSION");material.SetFloat("_Smoothness",smoothness);
        return material;
    }
    GameObject Draw(string title, Mesh mesh, Material material) {
        var g=new GameObject(title);g.transform.SetParent(transform,false);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        return g;
    }
    void Tube(string title, Vector3[] path, float[] radii, Material material, float oval=1) {
        var b=new StreetCinematic.Batch(); b.Pipe(path,radii,10,oval);
        var mesh=b.Make();mesh.name=title; meshes.Add(mesh);Draw(title,mesh,material);
    }
    void Flat(string title, Vector3 c, Vector2 radii, float yaw, float seed, Material material, int n=48) {
        var v=new Vector3[1+n]; var tri=new int[n*3];
        v[0]=c+Vector3.up*.0017f;
        float cos=Mathf.Cos(yaw),sin=Mathf.Sin(yaw);
        for(int i=0;i<n;i++) {
            float a=i*2*Mathf.PI/n;
            float edge=1+.17f*Mathf.Sin(a*3+seed)+.11f*Mathf.Sin(a*5-1.6f*seed)+.055f*Mathf.Sin(a*9+seed);
            var p=new Vector2(Mathf.Cos(a)*radii.x,Mathf.Sin(a)*radii.y)*edge;
            v[1+i]=c+new Vector3(p.x*cos+p.y*sin,Mathf.Sin(a*5+seed)*.0008f,p.y*cos-p.x*sin);
            tri[3*i]=0;tri[3*i+1]=1+(i+1)%n;tri[3*i+2]=1+i;
        }
        var mesh=new Mesh{name=title,vertices=v,triangles=tri};
        mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
        Draw(title,mesh,material);
    }
    void OnDestroy() {
        foreach(var mesh in meshes) Release(mesh);
        Release(wet);Release(spill);Release(glint);Release(rippleMaterial);
    }
    static void Release(Object o) {
        if (!o) return;
        if(Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }
}
}
