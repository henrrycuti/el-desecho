using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public sealed class SewerWaterFx : MonoBehaviour {
    const int RingCount = 12;
    const int Points = 32;
    sealed class Ring {
        public LineRenderer line;
        public Vector3 center;
        public float started, duration, maxRadius, alpha;
    }

    static SewerWaterFx current;
    readonly List<Bounds> surfaces = new();
    readonly List<(Bounds bounds, LineRenderer line)> flow = new();
    readonly Ring[] rings = new Ring[RingCount];
    Material ink, splashInk;
    Texture2D dropletMask;
    ParticleSystem droplets;
    int nextRing;
    readonly System.Random dripsRandom = new(7319);
    bool sewerDrips, hasDrip;
    float nextDrip, dripImpactTime;
    Vector3 dripImpact;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Setup;
        SceneManager.sceneLoaded += Setup;
    }

    static void Setup(Scene scene, LoadSceneMode mode) {
        if (mode == LoadSceneMode.Additive || !scene.name.StartsWith("P1_") && !scene.name.StartsWith("C")) return;
        var surfaces = new List<Bounds>();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                if (r.name == "Agua" || r.name == "Agua profunda") surfaces.Add(r.bounds);
        if (surfaces.Count == 0) return;
        var go = new GameObject("Agua / ondas y corriente");
        SceneManager.MoveGameObjectToScene(go, scene);
        current = go.AddComponent<SewerWaterFx>();
        current.surfaces.AddRange(surfaces);
        current.Prepare(scene);
    }

    void Prepare(Scene scene) {
        sewerDrips = scene.name is "P1_Alcantarilla" or "C2_TresCaminos" or "C3_Investigacion" or "C4_PuertaSalida";
        var shader = Shader.Find("Sprites/Default");
        if (!shader) return;
        ink = new Material(shader);
        var dropletsObject = new GameObject("Agua / salpicaduras reutilizables");
        dropletsObject.transform.SetParent(transform,false);
        droplets = dropletsObject.AddComponent<ParticleSystem>();
        var main = droplets.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 48;
        main.gravityModifier = .75f;
        var emission = droplets.emission;
        emission.enabled = false;
        var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader) {
            dropletMask=SoftDropMask();
            splashInk=new Material(particleShader){name="Agua: gotas suaves"};
            splashInk.SetTexture("_BaseMap",dropletMask);
            splashInk.SetFloat("_Surface",1);
            splashInk.SetFloat("_ZWrite",0);
            splashInk.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            splashInk.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            splashInk.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
            splashInk.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            splashInk.SetOverrideTag("RenderType","Transparent");
            splashInk.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            splashInk.renderQueue=(int)RenderQueue.Transparent;
            droplets.GetComponent<ParticleSystemRenderer>().sharedMaterial=splashInk;
        }
        droplets.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        for (int i = 0; i < rings.Length; i++) {
            var line = Line("Onda " + i, Points, .017f);
            line.loop = true;
            line.enabled = false;
            rings[i] = new Ring { line = line };
        }
        if (scene.name != "C2_TresCaminos") return;
        var spawn = FindAnyObjectByType<FirstPersonController>();
        Vector3 origin = spawn ? spawn.transform.position : Vector3.zero;
        var bounds = new List<Bounds>(surfaces);
        bounds.Sort((a,b) => (a.center-origin).sqrMagnitude.CompareTo((b.center-origin).sqrMagnitude));
        for (int i = 0; i < Mathf.Min(4, bounds.Count); i++) {
            var line = Line("Rastro de corriente " + i, 2, .045f);
            line.startColor = new Color(.55f, .77f, .72f, 0f);
            line.endColor = new Color(.55f, .77f, .72f, .22f);
            flow.Add((bounds[i], line));
        }
    }

    LineRenderer Line(string label, int count, float width) {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = ink;
        line.positionCount = count;
        line.widthMultiplier = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    static Texture2D SoftDropMask() {
        // One small shared mask, not a texture or allocation per airborne drop.
        const int side=32;
        var texture=new Texture2D(side,side,TextureFormat.RGBA32,false,true) {
            name="Mascara eliptica suave de gota",
            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
        };
        var pixels=new Color32[side*side];
        for(int y=0;y<side;y++) for(int x=0;x<side;x++) {
            float v=(y+.5f)*2f/side-1f;
            float u=((x+.5f)*2f/side-1f)/(.63f-.13f*v);
            float r2=u*u+v*v/.91f;
            float alpha=Mathf.Clamp01((1f-r2)*1.75f);
            alpha=alpha*alpha*(3f-2f*alpha);
            float highlight=.74f+.23f*Mathf.Exp(-9f*((u+.30f)*(u+.30f)+(v-.20f)*(v-.20f)));
            var grey=(byte)Mathf.RoundToInt(255f*highlight);
            pixels[y*side+x]=new Color32(grey,grey,grey,(byte)Mathf.RoundToInt(alpha*255f));
        }
        texture.SetPixels32(pixels);texture.Apply(false,true);return texture;
    }

    void OnDestroy() {
        if (current == this) current = null;
        Release(ink);Release(splashInk);Release(dropletMask);
    }
    static void Release(Object obj) {
        if(!obj) return;
        if(Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
    }

    static bool InsideXZ(Bounds b, Vector3 p) =>
        p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;

    public static bool Crossing(Vector3 from, Vector3 to, out Vector3 impact) {
        impact = Vector3.zero;
        if (!current || from.y - to.y < .001f) return false;
        float nearest = float.PositiveInfinity;
        foreach (var b in current.surfaces) {
            float y = b.max.y;
            if (y > from.y || y < to.y) continue;
            float t = (from.y - y) / (from.y - to.y);
            if (t >= nearest) continue;
            var p = Vector3.LerpUnclamped(from, to, t);
            if (!InsideXZ(b, p)) continue;
            nearest = t;
            impact = p;
        }
        return !float.IsPositiveInfinity(nearest);
    }

    public static void Footstep(Vector3 p, bool running) {
        if (!current) return;
        float best = float.PositiveInfinity;
        Vector3 at = p;
        foreach (var b in current.surfaces) {
            if (!InsideXZ(b, p)) continue;
            float d = Mathf.Abs(p.y - b.max.y);
            if (d > .5f || d >= best) continue;
            best = d;
            at.y = b.max.y;
        }
        if (!float.IsPositiveInfinity(best)) {
            current.AddRing(at, running ? .63f : .34f, running ? .41f : .23f, .60f);
            current.Splash(at, running ? 5 : 2, running ? .9f : .58f);
        }
    }

    public static void Impact(Vector3 p) {
        if (!current) return;
        current.AddRing(p, .9f, .43f, .65f);
        current.AddRing(p, .48f, .33f, .50f);
        current.Splash(p,12,1.3f);
    }

    void Splash(Vector3 point, int count, float lift) {
        if (!droplets || !splashInk) return;
        for (int i = 0; i < count; i++) {
            var radial=Random.insideUnitCircle * .7f;
            var settings = new ParticleSystem.EmitParams {
                position = point + Vector3.up * .035f,
                velocity = new Vector3(radial.x, Random.Range(.45f,lift),radial.y),
                startSize = Random.Range(.018f,.042f),
                startLifetime = Random.Range(.18f,.36f),
                startColor = new Color(.62f,.74f,.73f,.84f)
            };
            droplets.Emit(settings,1);
        }
    }

    void AddRing(Vector3 point, float radius, float alpha, float duration) {
        var ring = rings[nextRing++ % RingCount];
        if (ring == null) return;
        ring.center = point + Vector3.up * .022f;
        ring.started = Time.time;
        ring.maxRadius = radius;
        ring.alpha = alpha;
        ring.duration = duration;
        DrawRing(ring, 0);
        ring.line.enabled = true;
    }

    static void DrawRing(Ring ring, float t) {
        float radius = Mathf.Lerp(.05f, ring.maxRadius, t);
        var color = new Color(.53f, .66f, .65f, ring.alpha * (1f-t));
        ring.line.startColor = color;
        ring.line.endColor = color;
        for (int i = 0; i < Points; i++) {
            float angle = i * (Mathf.PI * 2f / Points);
            float edge=1f+.027f*Mathf.Sin(angle*3f+t*.9f)+.014f*Mathf.Sin(angle*7f);
            ring.line.SetPosition(i, ring.center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (radius*edge));
        }
    }

    void UpdateDrips() {
        if (!sewerDrips || !droplets || !splashInk) return;
        if (hasDrip && Time.time >= dripImpactTime) {
            hasDrip = false;
            AddRing(dripImpact, .21f, .31f, .56f);
            Splash(dripImpact, 2, .64f);
        }
        if (hasDrip || Time.time < nextDrip) return;
        nextDrip = Time.time + .65f + (float)dripsRandom.NextDouble() * 1.05f;
        var player = FirstPersonController.Current;
        if (!player) return;
        Vector3 origin = player.transform.position;
        int start = dripsRandom.Next(surfaces.Count);
        for (int i = 0; i < surfaces.Count; i++) {
            var b = surfaces[(start + i) % surfaces.Count];
            if (b.SqrDistance(origin) > 81f) continue;
            var at = new Vector3(
                Mathf.Lerp(b.min.x, b.max.x, .2f + (float)dripsRandom.NextDouble() * .6f),
                b.max.y,
                Mathf.Lerp(b.min.z, b.max.z, .2f + (float)dripsRandom.NextDouble() * .6f));
            if (Mathf.Abs(at.y - origin.y) > 1.8f) continue;
            if (!Physics.Raycast(at + Vector3.up * .20f, Vector3.up, out var roof, 5f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float height = Mathf.Min(2.7f, roof.point.y - at.y - .14f);
            if (height < 1.35f) continue;
            const float speed = 3f;
            float gravity = Mathf.Max(.01f, -Physics.gravity.y * .75f);
            float flight = 2f * height / (speed + Mathf.Sqrt(speed * speed + 2f * gravity * height));
            droplets.Emit(new ParticleSystem.EmitParams {
                position = at + Vector3.up * height, velocity = Vector3.down * speed,
                startLifetime = flight, startSize = .036f, startColor = new Color(.64f,.76f,.76f,.88f)
            },1);
            dripImpact = at;
            dripImpactTime = Time.time + flight;
            hasDrip = true;
            break;
        }
    }

    void Update() {
        UpdateDrips();
        foreach (var ring in rings) {
            if (ring == null || !ring.line.enabled) continue;
            float t = (Time.time-ring.started)/ring.duration;
            if (t >= 1f) ring.line.enabled = false;
            else DrawRing(ring, t);
        }
        for (int i = 0; i < flow.Count; i++) {
            var (b, line) = flow[i];
            float t = Mathf.Repeat(Time.time * .24f + i * .31f, 1f);
            var p = new Vector3(b.center.x + Mathf.Sin(i * 2f) * b.extents.x * .55f,
                b.max.y + .015f, Mathf.Lerp(b.min.z + .2f, b.max.z - .55f, t));
            line.SetPosition(0, p);
            line.SetPosition(1, p + Vector3.forward * .33f);
        }
    }
}
}
