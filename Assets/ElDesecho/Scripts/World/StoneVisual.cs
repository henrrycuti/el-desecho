using UnityEngine;

namespace ElDesecho {
public static class StoneVisual {
    const string Directory = "Props/Stones/";
    static readonly GameObject[] variants = new GameObject[3];
    static readonly Material[] materials = new Material[3];

    public static GameObject Attach(Transform parent, int variant, float diameter, bool restOnSurface) {
        int index = Mathf.Abs(variant % variants.Length);
        if (!variants[index]) variants[index] = Resources.Load<GameObject>(Directory + "Stone" + (index + 1));
        var source = variants[index];
        GameObject stone;
        if (source) stone = Object.Instantiate(source, parent, false);
        else {
            stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            stone.transform.SetParent(parent, false);
            stone.transform.localPosition = Vector3.zero;
            if (stone.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
        }
        stone.name = source ? "Piedra escaneada " + (index + 1) : "Piedra provisional";
        var renderers = stone.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return stone;
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) {
            bounds.Encapsulate(renderer.bounds);
            renderer.sharedMaterial = GetMaterial(index);
        }
        float width = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (width > .0001f) stone.transform.localScale *= diameter / width;
        bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        var center = bounds.center;
        if (restOnSurface) center.y = bounds.min.y;
        stone.transform.position += parent.position - center;
        return stone;
    }

    static Material GetMaterial(int index) {
        if (materials[index]) return materials[index];
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(shader) { name = "Roca de alcantarilla " + (index + 1), enableInstancing = true };
        var albedo = Resources.Load<Texture2D>(Directory + "Stone" + (index + 1) + "_Color");
        if (albedo) mat.SetTexture("_BaseMap", albedo);
        mat.SetColor("_BaseColor", albedo ? new Color(.69f, .70f, .66f) : new Color(.31f, .32f, .30f));
        mat.SetFloat("_Smoothness", .15f);
        materials[index] = mat;
        return mat;
    }
}
}
