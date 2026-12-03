using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
internal static class AdrenalineSyringe {
    internal const string ModelName = "Jeringa medica de adrenalina";
    const string Asset = "Props/Adrenaline/";
    static Material steel, glass, liquid;

    internal static bool TryAttach(Transform item) {
        if (item.Find(ModelName)) return true;
        var model = Resources.Load<GameObject>(Asset+"MedicalSyringe");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!model || !shader) return false;
        if (!steel) Setup(shader);
        var syringe = UnityEngine.Object.Instantiate(model,item,false);
        syringe.name = ModelName;
        syringe.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        var parentScale = item.lossyScale;
        syringe.transform.localScale = new Vector3(Inverse(parentScale.x),Inverse(parentScale.y),Inverse(parentScale.z));
        var parts = syringe.GetComponentsInChildren<MeshRenderer>(true);
        if (parts.Length != 3) return RemoveInvalid(syringe);
        bool hasSteel = false, hasGlass = false, hasLiquid = false;
        foreach (var p in parts) {
            if (p.name.IndexOf("Glass",StringComparison.OrdinalIgnoreCase)>=0) { p.sharedMaterial = glass; hasGlass=true; }
            else if (p.name.IndexOf("Liquid",StringComparison.OrdinalIgnoreCase)>=0) { p.sharedMaterial = liquid; hasLiquid=true; }
            else if (p.name.IndexOf("Steel",StringComparison.OrdinalIgnoreCase)>=0) { p.sharedMaterial = steel; hasSteel=true; }
            p.shadowCastingMode = ShadowCastingMode.Off;
        }
        if (!hasSteel || !hasGlass || !hasLiquid) return RemoveInvalid(syringe);
        var bounds = ModelBounds(parts);
        var localScale = syringe.transform.localScale;
        var length = Mathf.Max(bounds.size.x, bounds.size.z);
        if (!(length>1e-6f) || float.IsInfinity(length)) return RemoveInvalid(syringe);
        syringe.transform.localScale = localScale * (.181f / length);
        bounds = ModelBounds(parts);
        var tray = item.parent ? item.parent.Find("Consola") : null;
        float top = item.position.y-.04f;
        if (tray && tray.TryGetComponent<Renderer>(out var counter)) top=counter.bounds.max.y;
        syringe.transform.position += new Vector3(item.position.x-bounds.center.x,top+.001f-bounds.min.y,item.position.z-bounds.center.z);
        return true;
    }

    static float Inverse(float scale) => 1f/Mathf.Max(.0001f, Mathf.Abs(scale));

    static Bounds ModelBounds(MeshRenderer[] parts) {
        var b = parts[0].bounds;
        foreach(var p in parts) b.Encapsulate(p.bounds);
        return b;
    }

    static bool RemoveInvalid(GameObject go) {
        go.SetActive(false);
        if (Application.isPlaying) UnityEngine.Object.Destroy(go);
        else UnityEngine.Object.DestroyImmediate(go);
        return false;
    }

    static void Setup(Shader shader) {
        steel = Surface(shader,"Acero de jeringa",new Color(.94f,.94f,.93f),.58f,.45f);
        var texture = Resources.Load<Texture2D>(Asset+"SteelAlbedo");
        if (texture) steel.SetTexture("_BaseMap",texture);
        glass = Surface(shader,"Vidrio de jeringa",new Color(.93f,.95f,.91f,.32f),.79f,.08f);
        var glassTexture = Resources.Load<Texture2D>(Asset+"GlassAlbedo");
        if (glassTexture) glass.SetTexture("_BaseMap",glassTexture);
        glass.SetFloat("_Surface",1);
        glass.SetFloat("_ZWrite",0);
        glass.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
        glass.SetOverrideTag("RenderType","Transparent");
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.renderQueue=(int)RenderQueue.Transparent;
        liquid = Surface(shader,"Dosis ambar de adrenalina",new Color(.95f,.47f,.075f),.62f,.0f);
        liquid.EnableKeyword("_EMISSION");
        liquid.SetColor("_EmissionColor",new Color(.49f,.18f,.015f));
    }

    static Material Surface(Shader shader,string label,Color color,float smoothness,float metallic) {
        var m = new Material(shader){ name=label };
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Smoothness",smoothness);
        m.SetFloat("_Metallic",metallic);
        return m;
    }
}
}
