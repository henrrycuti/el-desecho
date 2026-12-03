using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class LabLockerDoor : MonoBehaviour {
    public const string PivotName = "Bisagra funcional del casillero";
    const float OpenAngle = 104f;
    const float ClosedAngle = 0f;
    Transform pivot;
    BoxCollider solid;
    Interactable action;
    Vector3 shutCenter;
    float angle = OpenAngle;
    bool targetClosed;
    string eventId;
    static int nextDoor;
    readonly Collider[] nearby = new Collider[12];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() {
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
    }
    static void OnScene(Scene scene, LoadSceneMode mode) { Install(scene); }

    public static LabLockerDoor[] Install(Scene scene) {
        if (scene.name != "C1_Laboratorio" || !scene.isLoaded) return System.Array.Empty<LabLockerDoor>();
        return scene.GetRootGameObjects()
            .SelectMany(x => x.GetComponentsInChildren<HidingSpot>(true))
            .Select(x => x.transform.parent).Where(x => x && x.name == "Casillero" && x.Find("Puerta abierta"))
            .Distinct().Select(x => {
                var existing = x.GetComponent<LabLockerDoor>();
                if (existing) return existing;
                var door = x.gameObject.AddComponent<LabLockerDoor>();
                door.Setup(x.Find("Puerta abierta"));
                return door;
            }).ToArray();
    }

    void OnEnable() { StoryEvents.Raised += OnEvent; }
    void OnDisable() { StoryEvents.Raised -= OnEvent; if (solid) solid.enabled = false; }
    void OnEvent(string id) { if (id == eventId && action) RequestToggle(); }

    void Setup(Transform previous) {
        eventId = "casillero-puerta-" + (++nextDoor);
        var source = previous.GetComponent<Renderer>();
        var frame = new GameObject(PivotName);
        pivot = frame.transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = new Vector3(.472f, 0, .457f);
        var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leaf.name = "Hoja de metal abatible";
        leaf.transform.SetParent(pivot, false);
        leaf.transform.localPosition = new Vector3(-.468f, 1.1f, 0);
        leaf.transform.localScale = new Vector3(.936f, 2.1f, .047f);
        if (source) {
            leaf.GetComponent<MeshRenderer>().sharedMaterial = source.sharedMaterial;
            source.enabled = false;
        }
        var pull = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pull.name = "Tirador";
        pull.transform.SetParent(pivot, false);
        pull.transform.localPosition = new Vector3(-.88f, 1.22f, .055f);
        pull.transform.localScale = new Vector3(.045f, .20f, .065f);
        pull.GetComponent<Collider>().enabled = false;
        var frameMaterial = transform.Find("Lado")?.GetComponent<Renderer>();
        if (frameMaterial) pull.GetComponent<Renderer>().sharedMaterial = frameMaterial.sharedMaterial;
        solid = leaf.GetComponent<BoxCollider>();
        solid.enabled = false; // no surprise collisions on the open side or during motion
        var click = leaf.AddComponent<BoxCollider>();
        click.size = new Vector3(1.15f, 1.05f, 3.5f);
        click.isTrigger = true;
        action = leaf.AddComponent<Interactable>();
        action.onlyWhenObjective = false;
        action.singleUse = false;
        action.prompt = "Cerrar casillero";
        action.eventId = eventId;
        shutCenter = frame.transform.localPosition + leaf.transform.localPosition;
        pivot.localRotation = Quaternion.Euler(0, angle, 0);
    }

    public bool Closed => solid && solid.enabled;
    public float Angle => angle;

    public bool RequestToggle() {
        if (!pivot) return false;
        if (!targetClosed && PlayerWouldBeInTheDoor()) return false;
        targetClosed = !targetClosed;
        if (!targetClosed) solid.enabled = false;
        action.prompt = targetClosed ? "Abrir casillero" : "Cerrar casillero";
        return true;
    }

    bool PlayerWouldBeInTheDoor() {
        int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(shutCenter), new Vector3(.47f, 1.04f, .10f), nearby,
            transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (nearby[i] && nearby[i].GetComponentInParent<FirstPersonController>()) return true;
        return count == nearby.Length;
    }

    void Update() { Advance(Time.deltaTime); }

    // Same movement method used by the lightweight editor regression.
    public void Advance(float seconds) {
        if (!pivot) return;
        if (targetClosed && !Closed && PlayerWouldBeInTheDoor()) {
            targetClosed = false;
            action.prompt = "Cerrar casillero";
        }
        angle = Mathf.MoveTowards(angle, targetClosed ? ClosedAngle : OpenAngle, 280f * seconds);
        pivot.localRotation = Quaternion.Euler(0, angle, 0);
        solid.enabled = targetClosed && Mathf.Approximately(angle, ClosedAngle);
    }
}
}
