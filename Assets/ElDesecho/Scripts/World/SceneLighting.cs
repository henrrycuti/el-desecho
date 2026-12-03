using UnityEngine;
using UnityEngine.Rendering;

namespace ElDesecho {
public static class SceneLighting {
    public const float EnvironmentScale = .70f;

    public static Color Dim(Color color, float scale = EnvironmentScale) =>
        new Color(color.r * scale, color.g * scale, color.b * scale, color.a);

    public static void Apply(FirstPersonController player, bool sewer) {
        var ambientMode = RenderSettings.ambientMode;
        RenderSettings.ambientIntensity *= (sewer ? .48f : .65f)
            * (ambientMode == AmbientMode.Skybox ? EnvironmentScale : 1f);
        if (ambientMode == AmbientMode.Trilight) {
            RenderSettings.ambientSkyColor = Dim(RenderSettings.ambientSkyColor, (sewer ? .74f : 1f) * EnvironmentScale);
            RenderSettings.ambientEquatorColor = Dim(RenderSettings.ambientEquatorColor);
            RenderSettings.ambientGroundColor = Dim(RenderSettings.ambientGroundColor);
        } else if (ambientMode == AmbientMode.Flat || sewer) {
            RenderSettings.ambientLight = Dim(RenderSettings.ambientLight,
                (sewer ? .74f : 1f) * (ambientMode == AmbientMode.Flat ? EnvironmentScale : 1f));
        }
        foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) {
            if (light.gameObject.scene != player.gameObject.scene || light.transform.IsChildOf(player.transform)
                || light.GetComponent<Beacon>() || light.type == LightType.Rectangle || light.type == LightType.Disc) continue;
            float scale = (sewer ? .47f : .62f) * EnvironmentScale;
            if (light.TryGetComponent<FlickerLight>(out var flicker)) flicker.ScaleIntensity(scale);
            else light.intensity *= scale;
        }
    }
}
}