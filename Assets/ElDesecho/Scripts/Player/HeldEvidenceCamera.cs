using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class HeldEvidenceCamera : MonoBehaviour {
    public const string ResourcePath = "ViewModels/Evidencia/CameraEdrigoLOD";
    public const float AimTolerance = .135f;
    const uint CameraLightingLayer = 1u << 7;
    static readonly Vector3 Lowered = new(.19f, -.30f, .29f);
    static readonly Vector3 Raised = new(.14f, -.102f, .29f);
    FirstPersonController player;
    Camera eyes;
    Interactable[] targets = Array.Empty<Interactable>();
    Interactable candidate;
    bool guideUnlocked,guideVisible;
    float nextGuideCheck,guideMeters;
    int guideTurn;
    Vector3 guidePoint;
    Transform rig;
    float rise;
    float recoil;
    float lastPhoto = -100;
    Material[] materials = Array.Empty<Material>();

    public bool Ready => rig && eyes;
    internal bool UseLeftHand { get; set; }
    internal float RaiseAmount => Ready ? Mathf.SmoothStep(0, 1, rise) : 0;
    public bool HasCandidate => Ready && candidate && candidate.isActiveAndEnabled && candidate.Available;

    public bool Install(FirstPersonController controller) {
        if (Ready) return true;
        player = controller;
        if (!controller || !controller.head) return false;
        eyes = controller.head.GetComponentInChildren<Camera>();
        var model = Resources.Load<GameObject>(ResourcePath);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!eyes || !model || !shader) return false;
        rig = new GameObject("Camara de evidencia 3D").transform;
        rig.SetParent(eyes.transform, false);
        var cameraModel = Instantiate(model, rig, false);
        cameraModel.name = "Edrigo - camara optimizada";
        var renderers = cameraModel.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) {
            if (Application.isPlaying) Destroy(rig.gameObject);
            else DestroyImmediate(rig.gameObject);
            rig = null;
            return false;
        }
        var unique = new System.Collections.Generic.Dictionary<Material, Material>();
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers) {
            bounds.Encapsulate(renderer.bounds);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderingLayerMask = CameraLightingLayer;
            var original = renderer.sharedMaterials;
            for (int i = 0; i < original.Length; i++) {
                var old = original[i];
                if (!old) continue;
                if (!unique.TryGetValue(old, out var converted))
                    unique[old] = converted = MakeSurface(shader, old);
                original[i] = converted;
            }
            renderer.sharedMaterials = original;
        }
        materials = new Material[unique.Count];
        unique.Values.CopyTo(materials, 0);
        float max = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        float factor = .148f / Mathf.Max(.0001f, max);
        var center = rig.InverseTransformPoint(bounds.center);
        cameraModel.transform.localScale *= factor;
        cameraModel.transform.localPosition = (cameraModel.transform.localPosition - center) * factor;
        foreach (var collider in cameraModel.GetComponentsInChildren<Collider>()) collider.enabled = false;
        AddSoftLight("Luz principal de camara FP", new Vector3(-.092f,.135f,-.17f),
            new Color(.88f,.94f,1f), .94f, .57f);
        AddSoftLight("Relleno de camara FP", new Vector3(.146f,.041f,-.061f),
            new Color(.82f,.91f,1f), .32f, .39f);
        rig.localPosition = Lowered;
        rig.gameObject.SetActive(false);
        targets = Array.FindAll(FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None),
            x => x.photo && x.gameObject.scene == controller.gameObject.scene);
        return true;
    }

    void AddSoftLight(string lightName, Vector3 position, Color color, float intensity, float range) {
        var lighting = new GameObject(lightName);
        lighting.transform.SetParent(rig, false);
        lighting.transform.localPosition = position;
        var light = lighting.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        light.GetUniversalAdditionalLightData().renderingLayers = CameraLightingLayer;
    }

    static Texture2D DetailMap(string name) => Resources.Load<Texture2D>("ViewModels/Evidencia/" + name);

    static Material MakeSurface(Shader shader, Material source) {
        var m = new Material(shader) { name = source.name + " - URP" };
        string label = source.name.ToLowerInvariant().Replace('_','.');
        bool rearScreen = label.Contains("material.016") || label.Contains("rear lcd");
        bool topScreen = label.Contains("screen") && !rearScreen;
        bool screen = rearScreen || topScreen;
        bool bodyMarks = label.Contains("labels2");
        bool lensMarks = label.Contains("labels.003");
        bool socketMarks = label.Contains("labels3");
        bool lettering = bodyMarks || lensMarks || socketMarks;
        bool engraving = label.Contains("lens text");
        bool metal = label.Contains("metal") || label.Contains("srebro");
        bool paleMetal = label.Contains("white") || label.Contains("polished") || label.Contains("srebro");
        bool glass = label.Contains("glass");
        bool grip = label.Contains("leather") || label.Contains("guma") || label.Contains("rubber");
        bool seam = label.Contains("gap") || label.Contains("material.014");
        bool control = label.Contains("shiny") || label.Contains("plasticmaterial.005");
        bool redMark = label.Contains("material.015");
        bool amberMark = label.Contains("material.013");
        Texture baseMap = null;
        if (source.HasProperty("_BaseMap")) baseMap = source.GetTexture("_BaseMap");
        if (!baseMap && source.HasProperty("_MainTex")) baseMap = source.GetTexture("_MainTex");
        var mapOverride = rearScreen ? DetailMap("RearLcdEdrigo") :
            topScreen ? DetailMap("ScreenEdrigo") :
            bodyMarks ? DetailMap("BodyLegendsEdrigo") :
            lensMarks ? DetailMap("LensLegendsEdrigo") :
            socketMarks ? DetailMap("PortsEdrigo") : null;
        if (mapOverride) baseMap = mapOverride;

        // Separate matte graphite, grainy rubber and polished edges without washing out the black camera.
        Color color = rearScreen ? new Color(.75f,.84f,.88f) :
            topScreen ? new Color(.72f,.78f,.74f) :
            lettering ? new Color(.70f,.74f,.75f) :
            engraving ? new Color(.41f,.44f,.45f) :
            redMark ? new Color(.57f,.075f,.035f) :
            amberMark ? new Color(.65f,.34f,.055f) :
            glass ? new Color(.08f,.13f,.18f) :
            paleMetal ? new Color(.39f,.42f,.45f) :
            metal ? new Color(.20f,.23f,.25f) :
            seam ? new Color(.031f,.038f,.047f) :
            control ? new Color(.19f,.22f,.25f) :
            grip ? new Color(.087f,.102f,.107f) :
            new Color(.135f,.158f,.171f);
        m.SetColor("_BaseColor", color);
        if (baseMap) m.SetTexture("_BaseMap", baseMap);
        if (rearScreen) {
            // The artist's rear LCD bitmap is stored with vertical origin opposite the imported FBX UV.
            m.SetTextureScale("_BaseMap", new Vector2(1,-1));
            m.SetTextureOffset("_BaseMap", Vector2.up);
            m.SetTextureScale("_EmissionMap", new Vector2(1,-1));
            m.SetTextureOffset("_EmissionMap", Vector2.up);
        }
        m.SetFloat("_Metallic", metal ? .57f : glass ? .14f : .015f);
        m.SetFloat("_Smoothness", glass || screen ? .83f : paleMetal ? .66f :
            metal || control ? .47f : grip ? .19f : .32f);
        if (!screen && !lettering && !engraving && !glass && !metal && !seam && !redMark && !amberMark) {
            var normal = DetailMap(grip ? "GripNormalEdrigo" : "ShellNormalEdrigo");
            if (normal) {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", grip ? .78f : .38f);
                m.EnableKeyword("_NORMALMAP");
            }
        }

        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", rearScreen ? new Color(.63f,.69f,.72f) :
            topScreen ? new Color(.15f,.21f,.18f) :
            lettering ? new Color(.21f,.23f,.24f) : color * (seam ? .12f : .28f));
        if ((screen || lettering) && baseMap) m.SetTexture("_EmissionMap", baseMap);
        if (lettering && baseMap) {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", .19f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        return m;
    }

    static Vector3 EvidencePoint(Interactable item) {
        var box = item.GetComponent<BoxCollider>();
        return box ? item.transform.TransformPoint(box.center) : item.transform.position;
    }

    public static bool InFrame(Vector3 point) =>
        point.z > 0 && Mathf.Abs(point.x - .5f) < AimTolerance && Mathf.Abs(point.y - .5f) < AimTolerance;

    public static bool HasLineOfSight(Camera camera, Interactable item, Transform playerRoot) {
        Vector3 to = EvidencePoint(item) - camera.transform.position;
        if (Physics.Raycast(camera.transform.position, to.normalized, out var hit,
            Mathf.Max(0, to.magnitude - .041f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) {
            if (playerRoot && hit.collider.transform.IsChildOf(playerRoot)) {
                var hits = Physics.RaycastAll(camera.transform.position, to.normalized,
                    Mathf.Max(0, to.magnitude - .041f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                foreach (var other in hits)
                    if (!other.collider.transform.IsChildOf(playerRoot) && !BelongsToEvidence(other.collider.transform, item))
                        return false;
                return true;
            }
            return BelongsToEvidence(hit.collider.transform, item);
        }
        return true;
    }

    static bool BelongsToEvidence(Transform collider, Interactable item) =>
        collider.IsChildOf(item.transform) ||
        (item.transform.parent && item.transform.name.StartsWith("Encuadre", StringComparison.Ordinal) &&
         collider.IsChildOf(item.transform.parent));

    public void UpdateAiming(bool locked) {
        candidate = null;
        guideUnlocked = Ready && !locked && !ChapterManager.TestMode;
        if (!guideUnlocked) { guideVisible=false; nextGuideCheck=0; return; }
        float best = float.PositiveInfinity;
        foreach (var item in targets) {
            if (!item || !item.isActiveAndEnabled || !item.Available) continue;
            Vector3 point = EvidencePoint(item);
            var projected = eyes.WorldToViewportPoint(point);
            if (projected.z <= 0 || projected.x < .09f || projected.x > .91f ||
                projected.y < .13f || projected.y > .87f) continue;
            var distance = Vector3.Distance(eyes.transform.position, point);
            if (distance > player.interactDistance + 1f) continue;
            float score = (new Vector2(projected.x, projected.y) - Vector2.one * .5f).sqrMagnitude + distance * .02f;
            if (score < best && HasLineOfSight(eyes, item, player.transform)) {
                candidate = item;
                best = score;
            }
        }
    }

    public bool IsFramed(Interactable focus) {
        if (!HasCandidate || (focus && candidate != focus)) return false;
        var p = EvidencePoint(candidate);
        return Vector3.Distance(eyes.transform.position, p) <= player.interactDistance &&
            InFrame(eyes.WorldToViewportPoint(p)) && HasLineOfSight(eyes, candidate, player.transform);
    }

    public bool TryTakePhoto(Interactable focus) {
        if (!IsFramed(focus)) return false;
        recoil = .032f;
        lastPhoto = Time.unscaledTime;
        candidate.Use();
        return true;
    }

    void LateUpdate() {
        if (!Ready) return;
        bool show = HasCandidate || Time.unscaledTime - lastPhoto < .20f;
        float dt = Time.deltaTime;
        rise = Mathf.MoveTowards(rise, show ? 1 : 0, dt * (show ? 5.25f : 6.75f));
        recoil = Mathf.MoveTowards(recoil, 0, dt * .24f);
        bool active = rise > .002f;
        if (rig.gameObject.activeSelf != active) rig.gameObject.SetActive(active);
        if (!active) return;
        float t = Mathf.SmoothStep(0f, 1f, rise);
        rig.localPosition = Vector3.Lerp(Lowered, Raised, t) - Vector3.forward * recoil;
        if (UseLeftHand) {
            var p=rig.localPosition; p.x=-Mathf.Abs(p.x); rig.localPosition=p;
        }
        float hand=UseLeftHand?-1f:1f;
        rig.localRotation = Quaternion.Euler(Mathf.Lerp(34f, -3f, t) - recoil * 70f, -10f*hand, Mathf.Lerp(-21f,-5f,t)*hand);
    }

    // Visible evidence guidance starts before the camera auto-raises.
    public bool TryGetEvidenceGuide(out Vector3 point, out float meters, out int turn) {
        point=default; meters=0; turn=0;
        if (!Ready || ChapterManager.TestMode) return false;
        float best=18f*18f;
        foreach (var item in targets) {
            if (!item || !item.isActiveAndEnabled || !item.Available) continue;
            var target=EvidencePoint(item);
            float distance=(target-eyes.transform.position).sqrMagnitude;
            if (distance>=best || !HasLineOfSight(eyes,item,player.transform)) continue;
            best=distance; point=target; meters=Mathf.Sqrt(distance);
        }
        if (meters<=0) return false;
        var v=eyes.WorldToViewportPoint(point);
        if (v.z>0 && v.x>.12f && v.x<.88f && v.y>.16f && v.y<.84f) return true;
        var local=eyes.transform.InverseTransformPoint(point);
        if (local.z<=0 || Mathf.Abs(local.x)>Mathf.Abs(local.y)) turn=local.x<0?-1:1;
        else turn=local.y<0?-2:2;
        return true;
    }

    void DrawEvidenceGuide(float s,float w,float h) {
        if (!guideUnlocked) return;
        if (Time.unscaledTime>=nextGuideCheck) {
            nextGuideCheck=Time.unscaledTime+.12f;
            guideVisible=TryGetEvidenceGuide(out guidePoint,out guideMeters,out guideTurn);
        }
        if (!guideVisible) return;
        var ink=new Color(1f,.82f,.41f,.95f);
        var v=eyes.WorldToViewportPoint(guidePoint);
        bool inView=guideTurn==0&&v.z>0&&v.x>.08f&&v.x<.92f&&v.y>.08f&&v.y<.92f;
        string distance="EVIDENCIA  ·  "+Mathf.Max(1,Mathf.RoundToInt(guideMeters))+" m";
        var label=Ui.Label(Mathf.Max(1,Mathf.RoundToInt(16*s)),TextAnchor.MiddleCenter,FontStyle.Bold);
        label.normal.textColor=ink;
        var pos=inView?new Vector2(v.x*w,(1-v.y)*h):new Vector2(w*.5f,h*.33f);
        if (inView) DrawCorners(pos,new Vector2(13,10)*s,7*s,1.75f*s,ink);
        string direction=guideTurn switch {-1=>"  ‹ GIRA A LA IZQUIERDA",-2=>"  ↓ MIRA ABAJO",1=>"  GIRA A LA DERECHA ›",2=>"  ↑ MIRA ARRIBA",_=>""};
        float width=(inView?166f:370f)*s;
        var box=new Rect(pos.x-width*.5f,pos.y-39*s,width,26*s);
        Ui.Fill(box,new Color(.025f,.040f,.036f,.85f));
        Ui.Shadowed(box,distance+direction,label);
    }

    public void DrawHud(float s, float w, float h) {
        if (Time.unscaledTime - lastPhoto < .85f) {
            string stamp = "EVIDENCIA REGISTRADA";
            Ui.Shadowed(new Rect(w * .31f, h * .41f, w * .38f, 32 * s), stamp,
                Ui.Label(Mathf.RoundToInt(20 * s), TextAnchor.MiddleCenter, FontStyle.Bold));
            return;
        }
        if (!HasCandidate) { DrawEvidenceGuide(s,w,h); return; }
        bool framed = IsFramed(player.Focus);
        var color = framed ? new Color(.58f, .93f, .70f, .95f) : new Color(.86f, .91f, .93f, .74f);
        var v = eyes.WorldToViewportPoint(EvidencePoint(candidate));
        var pin = new Vector2(v.x * w, (1f - v.y) * h);
        var center = new Vector2(w * .5f, h * .5f);
        DrawCorners(center, new Vector2(w * AimTolerance, h * AimTolerance), 15 * s, 1.75f * s, color);
        if (Vector2.Distance(pin, center) > 24f * s)
            DrawCorners(pin, new Vector2(10f, 7f) * s, 5 * s, 1.65f * s, color);
        string key = TouchControls.Enabled ? "USAR" : "E / CLIC";
        var label = framed ? key + " · TOMAR FOTO" :
            (Vector3.Distance(eyes.transform.position,EvidencePoint(candidate)) > player.interactDistance ?
                "ACÉRCATE A LA EVIDENCIA" : "CENTRA LA EVIDENCIA");
        Ui.Shadowed(new Rect(w * .3f, h * .646f, w * .4f, 36 * s), label,
            Ui.Label(Mathf.RoundToInt(18 * s), TextAnchor.MiddleCenter, FontStyle.Bold));
    }

    static void DrawCorners(Vector2 center, Vector2 half, float length, float thickness, Color color) {
        for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) {
            var corner = center + new Vector2(half.x * x, half.y * y);
            Ui.Fill(new Rect(corner.x - (x > 0 ? length : 0), corner.y, length, thickness), color);
            Ui.Fill(new Rect(corner.x, corner.y - (y > 0 ? length : 0), thickness, length), color);
        }
    }

    void OnDestroy() {
        foreach (var mat in materials) {
            if (!mat) continue;
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
        }
    }
}
}
