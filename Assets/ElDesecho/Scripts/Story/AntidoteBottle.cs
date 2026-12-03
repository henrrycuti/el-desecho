using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
internal static class AntidoteBottle {
    const string Resource = "Props/Antidote/";
    static Material glass, cork, concentrate, caseMetal;

    public static bool TryAttach(Transform pickup, float? supportY = null) {
        var prefab = Resources.Load<GameObject>(Resource + "GlassBottle");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!prefab || !shader) return false;
        if (!glass) SetupMaterials(shader);

        var bottle = UnityEngine.Object.Instantiate(prefab, pickup, false);
        bottle.name = "Frasco de vidrio con corcho";
        bottle.transform.localRotation = Quaternion.Euler(0, 18, 0);
        var parts = bottle.GetComponentsInChildren<MeshRenderer>(true);
        if (parts.Length == 0) return RemoveInvalid(bottle);

        MeshRenderer cap = null;
        var initialBounds = ModelBounds(parts);
        foreach (var part in parts) {
            bool isCap = part.name.IndexOf("Cork", StringComparison.OrdinalIgnoreCase) >= 0;
            part.sharedMaterial = isCap ? cork : glass;
            if (isCap) cap = part;
            else part.shadowCastingMode = ShadowCastingMode.Off;
        }
        if (!cap) return RemoveInvalid(bottle);
        // Some FBX exports use different units or axis baking. The cork tells us which end is up.
        var axis = cap.bounds.center - initialBounds.center;
        if (axis.sqrMagnitude > 1e-12f && Vector3.Dot(axis.normalized, Vector3.up) < .995f)
            bottle.transform.rotation = Quaternion.FromToRotation(axis.normalized, Vector3.up) * bottle.transform.rotation;
        var bounds = ModelBounds(parts);
        if (!(bounds.size.y > 1e-6f) || float.IsInfinity(bounds.size.y)) return RemoveInvalid(bottle);
        // Measured in world metres after parenting, so this factor also compensates the pickup's scale.
        bottle.transform.localScale *= .325f / bounds.size.y;
        bounds = ModelBounds(parts);

        // Seat the bottle on actual scenery, or add a small floor-supported sample stand.
        if (!supportY.HasValue) Physics.SyncTransforms();
        float restY = supportY ?? pickup.position.y - .19f;
        if (!supportY.HasValue && Physics.Raycast(pickup.position + Vector3.up * .11f, Vector3.down, out var floor, 1.55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && floor.normal.y > .9f) {
            if (floor.point.y > restY - .1f) restY = floor.point.y;
            else {
                float height = restY - floor.point.y;
                var box = Shape(pickup, PrimitiveType.Cube, "Soporte de muestras", new Vector3(.21f, height, .21f), caseMetal);
                box.transform.position = new Vector3(pickup.position.x, floor.point.y + height * .5f, pickup.position.z);
            }
        }
        bottle.transform.position += new Vector3(pickup.position.x - bounds.center.x, restY - bounds.min.y + .001f, pickup.position.z - bounds.center.z);

        float liquidDiameter = Mathf.Min(bounds.size.x, bounds.size.z) * .76f;
        float liquidHalfHeight = bounds.size.y * .195f;
        var liquid = Shape(pickup, PrimitiveType.Cylinder, "Concentrado azul luminoso",
            new Vector3(liquidDiameter, liquidHalfHeight, liquidDiameter), concentrate);
        liquid.transform.position = new Vector3(pickup.position.x, restY + liquidHalfHeight + .011f, pickup.position.z);
        liquid.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return true;
    }

    static Bounds ModelBounds(MeshRenderer[] parts) {
        var bounds = parts[0].bounds;
        foreach (var part in parts) bounds.Encapsulate(part.bounds);
        return bounds;
    }

    static bool RemoveInvalid(GameObject invalid) {
        invalid.SetActive(false);
        if (Application.isPlaying) UnityEngine.Object.Destroy(invalid);
        else UnityEngine.Object.DestroyImmediate(invalid);
        return false;
    }

    static GameObject Shape(Transform root, PrimitiveType type, string name, Vector3 scale, Material material) {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.rotation = Quaternion.identity;
        var inherited = go.transform.lossyScale;
        go.transform.localScale = new Vector3(scale.x / Mathf.Max(.0001f, Mathf.Abs(inherited.x)), scale.y / Mathf.Max(.0001f, Mathf.Abs(inherited.y)), scale.z / Mathf.Max(.0001f, Mathf.Abs(inherited.z)));
        if (go.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    static void SetupMaterials(Shader shader) {
        glass = Surface(shader, "Vidrio azul de antidoto", new Color(.15f,.4f,.9f,.24f), .83f);
        glass.SetFloat("_Surface", 1);
        glass.SetFloat("_ZWrite", 0);
        glass.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.renderQueue = (int)RenderQueue.Transparent;
        cork = Surface(shader, "Corcho sellado", new Color(.9f,.86f,.78f), .16f);
        var corkAlbedo = Resources.Load<Texture2D>(Resource + "CorkAlbedo");
        if (corkAlbedo) cork.SetTexture("_BaseMap", corkAlbedo);
        concentrate = Surface(shader, "Concentrado azul", new Color(.17f,.43f,.82f), .75f);
        concentrate.EnableKeyword("_EMISSION");
        concentrate.SetColor("_EmissionColor", new Color(.05f,.37f,1.1f));
        caseMetal = Surface(shader, "Metal del soporte de muestras", new Color(.21f,.24f,.24f), .35f);
        caseMetal.SetFloat("_Metallic", .4f);
    }

    static Material Surface(Shader shader, string title, Color color, float smoothness) {
        var material = new Material(shader) {name = title};
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        return material;
    }
}
}
