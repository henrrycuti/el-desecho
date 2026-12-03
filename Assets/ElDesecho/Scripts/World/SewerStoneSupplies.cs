using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public static class SewerStoneSupplies {
    public const string RootName = "Reposiciones de piedras de alcantarilla";
    const int Gap = 4;
    static readonly Vector2Int[] Directions = {Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left};
    static readonly Vector3[] Offsets = {Vector3.right * 1.32f, Vector3.left * 1.32f, Vector3.forward * 1.32f, Vector3.back * 1.32f};

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }

    static void Loaded(Scene scene, LoadSceneMode mode) {
        if (mode == LoadSceneMode.Single) Install(scene);
    }

    static bool Relevant(Scene scene) => scene.isLoaded && scene.name is
        "C2_TresCaminos" or "C3_Investigacion" or "C4_PuertaSalida";

    public static Transform Install(Scene scene) {
        if (!Relevant(scene)) return null;
        var roots = scene.GetRootGameObjects();
        var installed = roots.FirstOrDefault(x => x.name == RootName);
        if (installed) return installed.transform;
        var grid = roots.SelectMany(r => r.GetComponentsInChildren<CellGrid>(true)).FirstOrDefault();
        var spawnPoints = roots.SelectMany(r => r.GetComponentsInChildren<SpawnPoint>(true)).ToArray();
        var spawn = spawnPoints.FirstOrDefault(p => p.id == (scene.name == "C2_TresCaminos" ? "cruce" : "llegada"))
            ?? spawnPoints.FirstOrDefault();
        if (!spawn || !grid) return null;
        var start = grid.ToCell(spawn.transform.position);
        if (!grid.Walkable(start, false)) return null;
        var group = new GameObject(RootName).transform;
        SceneManager.MoveGameObjectToScene(group.gameObject, scene);
        Physics.SyncTransforms();
        var reachable = Distances(grid, new[] {start});
        var seeds = roots.SelectMany(r => r.GetComponentsInChildren<Interactable>(true))
            .Where(i => i.eventId == "piedras" && i.gameObject.activeInHierarchy)
            .Select(i => grid.ToCell(i.transform.position)).Where(reachable.ContainsKey).ToHashSet();
        seeds.Add(start);
        var waters = roots.SelectMany(r => r.GetComponentsInChildren<Renderer>())
            .Where(r => r.name is "Agua" or "Agua profunda").Select(r => r.bounds).ToArray();
        var locations = reachable.Keys.Where(c => c != start && CanHoldSupplies(grid.At(c))).ToList();
        while (locations.Count > 0) {
            var gaps = Distances(grid, seeds);
            var candidates = locations.Where(c => gaps[c] > Gap)
                .OrderByDescending(c => gaps[c]).ThenByDescending(c => CornerOrJunction(grid,c))
                .ThenBy(c => c.y).ThenBy(c => c.x).ToArray();
            if (candidates.Length == 0) break;
            bool added = false;
            foreach (var c in candidates) {
                locations.Remove(c);
                if (!TryPosition(grid, c, waters, out var p, out var material, out var height)) continue;
                // The same local staging meshes as the first set, without blocking collision.
                var slab = new GameObject($"Apoyo de reposicion {c.x},{c.y}");
                slab.transform.SetParent(group, false);
                slab.transform.position = p;
                ProgressionProps.BuildStoneSupport(slab, height, material);
                var props = new GameObject("Recoger dos piedras");
                props.transform.SetParent(slab.transform, false);
                props.transform.localPosition = Vector3.up * height;
                var box = props.AddComponent<BoxCollider>();
                box.center = Vector3.up * .22f;
                box.size = new Vector3(.68f, .44f, .60f);
                box.isTrigger = true;
                var item = props.AddComponent<Interactable>();
                item.prompt = "Recoger piedras";
                item.eventId = "piedras";
                item.give = "piedra,piedra";
                item.hideOnUse = true;
                item.onlyWhenObjective = false;
                for (int i = 0; i < 2; i++) {
                    var slot = new GameObject("Piedra de reposicion").transform;
                    slot.SetParent(props.transform, false);
                    slot.localPosition = new Vector3(i == 0 ? -.13f : .13f, 0, i == 0 ? -.04f : .06f);
                    slot.localRotation = Quaternion.Euler(0, 22f + 70f * i + c.x * 17, 0);
                    StoneVisual.Attach(slot, (i + c.x + c.y) % 3, .14f - i*.017f, true);
                }
                seeds.Add(c);
                added = true;
                break;
            }
            if (!added) break;
        }
        return group;
    }

    static bool CanHoldSupplies(char cell) => cell is not ('#' or 'd' or 'j' or 'r' or 'f' or 'S' or 'H' or 'Z' or 'K' or 'A' or 'B' or 'V' or 'R');
    static int CornerOrJunction(CellGrid grid, Vector2Int cell) {
        var next = Directions.Where(d => grid.Walkable(cell+d, false)).ToArray();
        return next.Length > 2 ? 2 : next.Length == 2 && next[0] != -next[1] ? 1 : 0;
    }

    public static Dictionary<Vector2Int,int> Distances(CellGrid grid, IEnumerable<Vector2Int> starts) {
        var result = new Dictionary<Vector2Int,int>();
        var queue = new Queue<Vector2Int>();
        foreach (var start in starts) if (result.TryAdd(start,0)) queue.Enqueue(start);
        while (queue.Count > 0) {
            var c = queue.Dequeue();
            foreach (var dir in Directions) {
                var next = c + dir;
                if (grid.Walkable(next, false) && result.TryAdd(next,result[c]+1)) queue.Enqueue(next);
            }
        }
        return result;
    }

    static bool TryPosition(CellGrid grid, Vector2Int cell, Bounds[] water, out Vector3 p, out Material mat, out float height) {
        var center = grid.Center(cell);
        foreach (var side in Offsets
            .OrderBy(s => grid.Walkable(grid.ToCell(center+s*3), false) ? 1 : 0)) {
            var spot = center + side;
            var ground = Physics.RaycastAll(spot + Vector3.up * .65f, Vector3.down, .8f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.normal.y > .75f && Mathf.Abs(h.point.y - center.y) < .24f
                    && !h.collider.GetComponentInParent<FirstPersonController>())
                .OrderBy(h => h.distance).FirstOrDefault();
            if (!ground.collider) continue;
            float top = water.Where(b => spot.x >= b.min.x && spot.x <= b.max.x && spot.z >= b.min.z && spot.z <= b.max.z)
                .Select(b => b.max.y).DefaultIfEmpty(ground.point.y).Max();
            float rise = Mathf.Max(.24f, top-ground.point.y+.11f);
            var focus = ground.point + Vector3.up*(rise+.20f);
            if (Physics.CheckSphere(focus,.32f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Physics.Linecast(center + Vector3.up * 1.58f, focus, ~0, QueryTriggerInteraction.Ignore)) continue;
            p = ground.point;
            mat = ground.collider.GetComponent<Renderer>()?.sharedMaterial;
            height = rise;
            return true;
        }
        p = default;
        mat = null;
        height = 0;
        return false;
    }
}
}
