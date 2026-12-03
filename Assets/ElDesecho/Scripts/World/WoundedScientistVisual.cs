using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class WoundedScientistVisual : MonoBehaviour {
    public const string VisualName = "Modelo 3D del cientifico herido";
    const string AssetRoot = "Characters/WoundedScientist/";
    Material ownedMaterial,ownedSeatMaterial;
    Mesh ownedSeatMesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }
    static void Loaded(Scene scene, LoadSceneMode mode) => Install(scene);

    public static Transform Install(Scene scene) {
        if (!scene.isLoaded || scene.name != "C1_Laboratorio") return null;
        var root = scene.GetRootGameObjects().FirstOrDefault(x => x.name == "C1_Laboratorio");
        if (!root) return null;
        var sequence = root.GetComponentInChildren<Chapter1Sequence>(true);
        var npc = sequence ? sequence.scientist : null;
        if (!npc) return null;
        var existing = npc.Find(VisualName);
        if (existing) return existing;
        var body = npc.Find("Cuerpo");
        var prompt = body ? body.GetComponent<Interactable>() : null;
        if (!prompt || prompt.eventId != "cientifico") return null;

        var prefab = Resources.Load<GameObject>(AssetRoot + "CientificoHerido");
        var albedo = Resources.Load<Texture2D>(AssetRoot + "BataCientifico");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!prefab || !albedo || !shader) return null;
        var pivot = new GameObject(VisualName).transform;
        pivot.SetParent(npc, false);
        var model = Instantiate(prefab, pivot, false);
        var meshes = model.GetComponentsInChildren<MeshRenderer>(true);
        if (meshes.Length == 0) {
            if (Application.isPlaying) Destroy(pivot.gameObject); else DestroyImmediate(pivot.gameObject);
            return null;
        }
        var state = pivot.gameObject.AddComponent<WoundedScientistVisual>();
        var material = state.ownedMaterial = new Material(shader) { name = "Bata del cientifico (CC BY)" };
        material.SetTexture("_BaseMap", albedo);
        material.SetColor("_BaseColor", new Color(.87f,.88f,.86f,1f));
        material.SetFloat("_Smoothness",.18f);
        foreach (var mesh in meshes) {
            mesh.sharedMaterial = material;
            mesh.shadowCastingMode = ShadowCastingMode.Off;
        }
        // Disable only the placeholder renderers; the original hit target and authored sequence still own the NPC.
        foreach (var name in new[] { "Cuerpo", "Cabeza", "Sangre en la bata" }) {
            var legacy = npc.Find(name);
            if (legacy && legacy.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = false;
        }
        state.Seat(root.transform,npc,shader);
        return pivot;
    }
    void Seat(Transform level,Transform npc,Shader shader) {
        var seat=new GameObject("Banco de apoyo LAB03").transform;
        seat.SetParent(level,false);
        seat.SetPositionAndRotation(npc.position,npc.rotation);
        ownedSeatMaterial=new Material(shader){name="Acero viejo del banco de apoyo"};
        ownedSeatMaterial.SetColor("_BaseColor",new Color(.22f,.24f,.21f));
        ownedSeatMaterial.SetFloat("_Metallic",.32f);
        ownedSeatMaterial.SetFloat("_Smoothness",.40f);
        var b=new StreetCinematic.Batch();
        b.Box(new Vector3(0,.465f,-.145f),new Vector3(.47f,.075f,.42f));
        foreach(float x in new[]{-.188f,.188f}) {
            foreach(float z in new[]{-.306f,.028f})
                b.Box(new Vector3(x,.212f,z),new Vector3(.039f,.424f,.043f));
            b.Box(new Vector3(x,.13f,-.143f),new Vector3(.045f,.036f,.33f));
        }
        ownedSeatMesh=b.Make();
        seat.gameObject.AddComponent<MeshFilter>().sharedMesh=ownedSeatMesh;
        var renderer=seat.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=ownedSeatMaterial;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
    }
    void OnDestroy() {
        foreach(var item in new Object[]{ownedMaterial,ownedSeatMaterial,ownedSeatMesh}) {
            if(!item) continue;
            if(Application.isPlaying) Destroy(item); else DestroyImmediate(item);
        }
    }
}
}
