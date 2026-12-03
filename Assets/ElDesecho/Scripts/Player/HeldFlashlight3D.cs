using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ElDesecho {
// Camera-space viewmodel, rendered by the scene camera so it receives the level's light and fog.
[DisallowMultipleComponent]
public sealed class HeldFlashlight3D : MonoBehaviour {
    const uint GloveRenderingLayer = 1u << 7;
    FirstPersonController player;
    CharacterController body;
    Transform rig;
    Material lens;
    Texture2D grain;
    readonly List<Mesh> meshes = new();
    readonly Dictionary<Material, List<Mesh>> parts = new();
    readonly List<Material> materials = new();
    float stride, gait, yaw, pitch, lensGlow = -1;
    Vector2 turn;

    public void Install(FirstPersonController controller) {
        player = controller;
        body = controller.GetComponent<CharacterController>();
        if (!controller.head || !controller.flashlight || rig != null) return;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) return;
        rig = new GameObject("Brazo y linterna 3D").transform;
        rig.SetParent(controller.head, false);
        var key = new GameObject("Luz suave del equipo FP");
        key.transform.SetParent(rig,false);
        key.transform.localPosition = new Vector3(.22f,.16f,.13f);
        var light = key.AddComponent<Light>();
        light.type = LightType.Point; light.intensity = .56f; light.range = .53f;
        light.color = new Color(.87f,.91f,.83f); light.shadows = LightShadows.None;
        light.GetUniversalAdditionalLightData().renderingLayers = GloveRenderingLayer;
        yaw = player.transform.eulerAngles.y;
        pitch = player.head.localEulerAngles.x;
        grain = MakeGrain();
        var metal = Part(shader, new Color(.27f,.29f,.28f), .62f, .46f);
        var rubber = Part(shader, new Color(.11f,.12f,.115f), .08f, .25f, true);
        // A little reflected colour preserves the flashlight outline without washing out the grip.
        metal.EnableKeyword("_EMISSION"); metal.SetColor("_EmissionColor",new Color(.007f,.008f,.007f));
        rubber.EnableKeyword("_EMISSION"); rubber.SetColor("_EmissionColor",new Color(.004f,.005f,.004f));
        lens = Part(shader, new Color(.35f,.45f,.38f), .38f, .88f);
        lens.EnableKeyword("_EMISSION");

        MountGlove(shader);
        var center = new Vector3(.085f,-.080f,.245f);
        var heading = new Vector3(-.255f,.19f,.948f).normalized;
        DrawTorch(metal, rubber, center-heading*.067f, center+heading*.107f);
        BatchMaterials();
        rig.gameObject.SetActive(Equipment.Flashlight);
    }

    void DrawTorch(Material metal, Material rubber, Vector3 back, Vector3 front) {
        var along = (front-back).normalized;
        Draw("Cuerpo de aluminio", metal, back, front, 22, 1f,
            (0f,.013f),(.03f,.017f),(.13f,.017f),(.16f,.014f),(.64f,.014f),
            (.72f,.021f),(.81f,.024f),(.93f,.024f),(.96f,.026f),(1f,.026f));
        Draw("Mango antideslizante", rubber, Vector3.Lerp(back,front,.15f), Vector3.Lerp(back,front,.66f), 16, 1f,
            (0f,.015f),(.08f,.016f),(.93f,.016f),(1f,.014f));
        for (int i = 0; i < 5; i++) {
            float t = .19f + .092f*i;
            Draw("Anillo de agarre", metal, Vector3.Lerp(back,front,t), Vector3.Lerp(back,front,t+.009f), 16, 1f, (0f,.0163f),(1f,.0163f));
        }
        Draw("Bisel", rubber, front - along*.013f, front+along*.003f, 22, 1f,
            (0f,.024f),(.18f,.026f),(.79f,.026f),(1f,.024f));
        Draw("Cristal", lens, front+along*.002f, front+along*.004f, 22, 1f, (0f,.0195f),(1f,.020f));

    }


    void MountGlove(Shader shader) {
        const string basePath = "ViewModels/Guante/";
        var hand = Resources.Load<Mesh>(basePath+"Guante");
        var sleeve = Resources.Load<Mesh>(basePath+"Manga");
        if (!hand || !sleeve) { Debug.LogWarning("Guante de linterna no disponible"); return; }
        var view = new GameObject("Guante descargado").transform;
        view.SetParent(rig,false);
        foreach (var mesh in new[]{hand,sleeve}) {
            bool glove = mesh==hand;
            var tone = glove ? new Color(.76f,.75f,.68f) : new Color(.66f,.69f,.61f);
            var mat = Part(shader,tone,0,glove ? .34f : .24f);
            var color = Resources.Load<Texture2D>(basePath+mesh.name+"_Color");
            var normal = Resources.Load<Texture2D>(basePath+mesh.name+"_Normal");
            if (color) {
                mat.SetTexture("_BaseMap",color);
                // Subtle camera exposure fill; does not add a light or affect the flashlight beam.
                mat.SetTexture("_EmissionMap",color);
                mat.SetColor("_EmissionColor",new Color(.15f,.15f,.13f));
                mat.EnableKeyword("_EMISSION");
            }
            if (normal) {
                mat.SetTexture("_BumpMap",normal); mat.SetFloat("_BumpScale",.78f);
                mat.EnableKeyword("_NORMALMAP");
            }
            var go=new GameObject(mesh.name);
            go.transform.SetParent(view,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.renderingLayerMask=GloveRenderingLayer;
            renderer.sharedMaterial=mat; renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.lightProbeUsage=LightProbeUsage.Off;
        }
    }

    void LateUpdate() {
        if (!rig || !player || !body) return;
        bool show = Equipment.Flashlight && player.flashlight && (ObjectiveManager.Instance == null || !ObjectiveManager.Instance.InDialogue);
        // Camera animation replaces the handheld prop, not the actual flashlight beam.
        float cameraLift = player.EvidenceCamera ? player.EvidenceCamera.RaiseAmount : 0f;
        if (player.EvidenceCamera && player.EvidenceCamera.UseLeftHand) cameraLift=0f;
        if (cameraLift > .83f) show = false;
        if (rig.gameObject.activeSelf != show) rig.gameObject.SetActive(show);
        float dt = Time.deltaTime;
        if (!show || dt <= 0) return;
        var v = body.velocity;
        float speed = new Vector2(v.x,v.z).magnitude;
        float activity = Mathf.Clamp01(speed / 3.2f);
        float blend = 1 - Mathf.Exp(-dt*7.5f);
        gait = Mathf.Lerp(gait, activity, blend);
        stride += speed*dt*4.15f;
        float y = player.transform.eulerAngles.y, p = player.head.localEulerAngles.x;
        var delta = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(yaw,y)/dt,-360,360), Mathf.Clamp(Mathf.DeltaAngle(pitch,p)/dt,-360,360));
        yaw = y; pitch = p;
        turn = Vector2.Lerp(turn, delta, blend);
        float breath = Mathf.Sin(Time.time*2f);
        rig.localPosition = new Vector3(Mathf.Sin(stride)*.0045f*gait - turn.x*.000021f,
            Mathf.Cos(stride*2f)*.0028f*gait + breath*.0013f + turn.y*.000014f - cameraLift*.16f, 0);
        rig.localRotation = Quaternion.Euler(-turn.y*.010f + cameraLift*19f, -turn.x*.009f, Mathf.Sin(stride)*1.05f*gait);
        float power = player.flashlight.enabled ? .62f : 0;
        if (power != lensGlow) {
            lensGlow = power;
            lens.SetColor("_EmissionColor", new Color(.71f,.91f,.67f)*power);
        }
    }

    Material Part(Shader shader, Color color, float metallic, float smooth, bool texture = false) {
        var m = new Material(shader);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (texture) m.SetTexture("_BaseMap", grain);
        materials.Add(m);
        return m;
    }

    static Texture2D MakeGrain() {
        const int n = 64;
        var t = new Texture2D(n,n,TextureFormat.RGBA32,true);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        var px = new Color32[n*n];
        var noise = new System.Random(179);
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
            var tone = (byte)Mathf.Clamp(215 + (x%2==y%2?19:-16) + noise.Next(-22,23), 0, 255);
            px[y*n+x] = new Color32(tone,tone,tone,255);
        }
        t.SetPixels32(px); t.Apply(true,true);
        return t;
    }

    void Draw(string label, Material material, Vector3 a, Vector3 b, int sides, float oval, params (float t,float radius)[] profile) {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        Vector3 axis = (b-a).normalized, u = Vector3.Cross(axis, Vector3.up).normalized;
        Vector3 w = Vector3.Cross(axis,u);
        for (int ring=0;ring<profile.Length;ring++) {
            var (at,radius) = profile[ring];
            for (int side=0;side<sides;side++) {
                float turn = side*Mathf.PI*2/sides;
                v.Add(Vector3.Lerp(a,b,at) + radius*(Mathf.Cos(turn)*u+Mathf.Sin(turn)*w*oval));
                uv.Add(new Vector2((float)side/sides,at));
                if (ring==0) continue;
                int x=(ring-1)*sides+side, y=(ring-1)*sides+(side+1)%sides;
                tri.Add(x); tri.Add(y); tri.Add(x+sides);
                tri.Add(y); tri.Add(y+sides); tri.Add(x+sides);
            }
        }
        int last=(profile.Length-1)*sides;
        for(int i=1;i<sides-1;i++) {
            tri.Add(0); tri.Add(i+1); tri.Add(i);
            tri.Add(last); tri.Add(last+i); tri.Add(last+i+1);
        }
        var m=new Mesh { name=label };
        m.SetVertices(v); m.SetUVs(0,uv); m.SetTriangles(tri,0); m.RecalculateNormals(); m.RecalculateBounds();
        if (!parts.TryGetValue(material, out var group)) parts[material] = group = new List<Mesh>();
        group.Add(m);
    }

    void BatchMaterials() {
        foreach (var entry in parts) {
            var source = entry.Value;
            var combine = new CombineInstance[source.Count];
            for(int i=0;i<source.Count;i++) combine[i].mesh = source[i];
            var mesh = new Mesh { name = "Equipo FP / " + meshes.Count };
            mesh.CombineMeshes(combine, true, false);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(rig, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var render = go.AddComponent<MeshRenderer>();
            render.renderingLayerMask=GloveRenderingLayer;
            render.sharedMaterial = entry.Key;
            render.shadowCastingMode = ShadowCastingMode.Off; // no phantom shadow on the level
            render.receiveShadows = true;
            render.lightProbeUsage = LightProbeUsage.Off;
            meshes.Add(mesh);
            foreach (var tmp in source) Dispose(tmp);
        }
        parts.Clear();
    }

    static void Dispose(Object obj) {
        if (!obj) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    void OnDestroy() {
        if (rig && rig.gameObject.scene.isLoaded) Dispose(rig.gameObject);
        foreach(var mesh in meshes) Dispose(mesh);
        foreach(var mat in materials) Dispose(mat);
        Dispose(grain);
    }
}
}
