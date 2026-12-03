using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
// Only the render mesh changes; the authored opening and its two BoxColliders are unchanged.
internal static class StreetFenceVisual {
    const string Resource = "Street/Fence/";

    public static Material MakeMaterial() {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var atlas = Resources.Load<Texture2D>(Resource + "RejaAtlas");
        if (!shader || !atlas) return null;
        var m = new Material(shader) { name = "Reja oxidada de malla", enableInstancing = true, renderQueue = (int)RenderQueue.AlphaTest };
        m.SetTexture("_BaseMap", atlas);
        m.SetColor("_BaseColor", new Color(.9f, .88f, .84f));
        m.SetFloat("_Cutoff", .18f);
        m.SetFloat("_AlphaClip", 1);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.SetFloat("_Metallic", .32f);
        m.SetFloat("_Smoothness", .42f);
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetColor("_EmissionColor", new Color(.024f,.026f,.023f));
        m.EnableKeyword("_EMISSION");
        return m;
    }

    public static bool Attach(GameObject model, Material material, Transform parent, float width) {
        if (!material || !model) return false;
        var view = Object.Instantiate(model, parent, false);
        view.name = "Malla modular de FrodoUndead";
        var renderers = view.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) {
            view.SetActive(false);
            return false;
        }
        var b = renderers[0].bounds;
        foreach (var r in renderers) {
            b.Encapsulate(r.bounds);
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off; // alpha-tested shadows cost too much on mobile
        }
        if (b.size.x < .01f || b.size.y < .01f || b.size.z < .001f) {
            view.SetActive(false);
            return false;
        }
        var scale = new Vector3((width + .06f) / b.size.x, 1.63f / b.size.y, .105f / b.size.z);
        var localCenter = parent.InverseTransformPoint(b.center);
        view.transform.localScale = scale;
        view.transform.localPosition = new Vector3(0, -.79f + .815f, 0) - Vector3.Scale(localCenter, scale);
        return true;
    }
}
}
