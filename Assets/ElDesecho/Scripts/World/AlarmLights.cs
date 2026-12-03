using UnityEngine;

namespace ElDesecho {
// Alarma del laboratorio: las luces frias pasan a rojo y parpadean, y suena una sirena.
public sealed class AlarmLights : MonoBehaviour {
    public Light[] lights = new Light[0];
    public Renderer[] panels = new Renderer[0];
    public Material alarmPanel;
    public UnityEngine.Rendering.Volume alarmVolume;
    public Color ambientAfter = new(.2f, .035f, .03f);
    public Color fogAfter = new(.05f, 0, 0);
    public bool Active { get; private set; }
    AudioSource siren;

    public void Activate() {
        if (Active) return;
        Active = true;
        foreach (var l in lights) {
            if (l == null) continue;
            l.color = new Color(1, .08f, .05f);
            if (l.TryGetComponent<FlickerLight>(out var flicker)) flicker.ScaleIntensity(1.1f);
            else {
                l.intensity *= 1.1f;
                l.gameObject.AddComponent<FlickerLight>().depth = .75f;
            }
        }
        foreach (var r in panels) if (r != null && alarmPanel != null) r.sharedMaterial = alarmPanel;
        if (alarmVolume != null) alarmVolume.weight = 1;
        // Balizas giratorias en algunas luces.
        for (int i = 0; i < lights.Length; i += 5) {
            if (lights[i] == null) continue;
            var beacon = new GameObject("Baliza").AddComponent<Light>();
            beacon.transform.SetParent(lights[i].transform, false);
            beacon.transform.localRotation = Quaternion.Euler(25, 0, 0);
            beacon.type = LightType.Spot;
            beacon.spotAngle = 35;
            beacon.range = 12;
            beacon.intensity = 6 * SceneLighting.EnvironmentScale;
            beacon.color = new Color(1, .05f, .02f);
            beacon.shadows = LightShadows.None;
            beacon.gameObject.AddComponent<Beacon>();
        }
        RenderSettings.ambientLight = SceneLighting.Dim(ambientAfter);
        RenderSettings.fogColor = fogAfter;
        var cam = Camera.main;
        if (cam != null) cam.backgroundColor = fogAfter;
        siren = gameObject.AddComponent<AudioSource>();
        var clip = Resources.Load<AudioClip>("Audio/Next/FacilityFailureAlarm");
        if (clip == null) {
            Debug.LogWarning("No se encontró el audio de la alarma roja del laboratorio", this);
            Destroy(siren);
            siren = null;
            return;
        }
        siren.playOnAwake = false;
        siren.spatialBlend = 0f;
        siren.clip = clip;
        siren.loop = true;
        siren.volume = .16f;
        siren.Play();
        activatedAt = Time.time;
    }

    float activatedAt;

    // La alarma empieza fuerte y en unos 25 s queda de fondo, para no cansar.
    void Update() {
        if (siren != null) siren.volume = Mathf.Lerp(.16f, .06f, (Time.time - activatedAt) / 25);
    }

    void OnDisable() { if (siren != null) siren.Stop(); }
}
}
