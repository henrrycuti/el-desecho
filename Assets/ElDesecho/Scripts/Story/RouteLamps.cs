using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public sealed class RouteLamps : MonoBehaviour {
    readonly List<GameObject> markers = new();
    ObjectiveStep step;
    bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }

    static void Loaded(Scene scene, LoadSceneMode mode) {
        if (mode != LoadSceneMode.Single ||
            !(scene.name.StartsWith("P1_") || scene.name.StartsWith("C") && scene.name.Length > 3 && scene.name[2] == '_')) return;
        new GameObject("Ruta / luces de emergencia").AddComponent<RouteLamps>();
    }

    void Update() {
        var active = ObjectiveManager.Instance?.Current;
        if (initialized && ReferenceEquals(step,active)) return;
        initialized = true;
        step = active;
        Clear();
        if (step == null) return;
        var route = step.gpsRoute;
        if (route != null)
            foreach (var point in route) {
                if (markers.Count >= 11) break;
                if (point) Add(point.position, false);
            }
        if (step.marker) Add(step.marker.position,true);
    }

    void Clear() {
        foreach (var marker in markers) if (marker) Destroy(marker);
        markers.Clear();
    }

    void Add(Vector3 pos, bool goal) {
        foreach (var marker in markers)
            if (Vector3.SqrMagnitude(marker.transform.position - pos) < 5f) return;
        // Keep only the authored light. A default primitive renders as magenta in URP/Android.
        var go = new GameObject(goal ? "Luz de salida o destino" : "Luz de ruta");
        go.transform.SetParent(transform,true);
        go.transform.position = pos + Vector3.up * (goal ? .48f : .16f);
        var tint = goal ? new Color(.21f,.77f,.48f) : new Color(.83f,.47f,.12f);
        var light = go.AddComponent<Light>();
        light.range = goal ? 2.6f : 1.2f;
        light.color = tint;
        light.intensity = goal ? 1.2f : .5f;
        light.shadows = LightShadows.None;
        markers.Add(go);
    }
}
}
