using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public static class SewerPierCollision {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }
    static void Loaded(Scene scene, LoadSceneMode mode) => Install(scene);
    public static int Install(Scene scene) {
        if (!scene.isLoaded || scene.name != "C3_Investigacion") return 0;
        int added = 0;
        foreach (var root in scene.GetRootGameObjects()) {
            var tunnels = root.transform.Find("Alcantarilla");
            if (!tunnels) continue;
            foreach (Transform cell in tunnels) {
                if (!cell.name.StartsWith("Celda ", StringComparison.Ordinal)) continue;
                foreach (Transform shell in cell) {
                    if (shell.name is not ("sewer_01" or "sewer-corner" or "sewer-end" or "broken_sewer")) continue;
                    foreach (var filter in shell.GetComponentsInChildren<MeshFilter>()) {
                        if (!filter.sharedMesh || !filter.TryGetComponent<Renderer>(out var renderer)
                            || !renderer.enabled || filter.GetComponent<Collider>()) continue;
                        // Solid triangle shape, not a box across the module's openings.
                        var collider = filter.gameObject.AddComponent<MeshCollider>();
                        collider.sharedMesh = filter.sharedMesh;
                        added++;
                    }
                }
            }
        }
        return added;
    }
}
}
