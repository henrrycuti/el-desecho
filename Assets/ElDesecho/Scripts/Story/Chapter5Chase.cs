using System.Collections;
using UnityEngine;

namespace ElDesecho {
// Capitulo 5: la ultima persecucion. Al abrir la puerta el chirrido despierta a las criaturas; El Deshecho
// persigue al jugador por cuatro tramos (cada tramo es un punto de control) con musica que se acelera.
// Una masa pequena cierra el paso en el segundo tramo (antidoto). Al final, la luz del amanecer la hace retroceder.
public sealed class Chapter5Chase : MonoBehaviour {
    public CreatureBrain hunter, blocker;
    public Transform[] segmentStarts = new Transform[4];
    public Transform blockerAt, exitPoint, retreatTo;
    public EventMover door;
    AudioSource effects; ThreatMusic chaseMusic; float chasePitch=1f; bool segmentStarted;
    bool ending;

    void OnEnable() => StoryEvents.Raised += OnEvent;
    void OnDisable() => StoryEvents.Raised -= OnEvent;

    void Awake() {
        // Capa 9: criaturas. Capa 10: puentes sobre las zanjas (solo para criaturas). Capa 11: cables y tuberias bajas (solo para el jugador).
        Physics.IgnoreLayerCollision(0, 10, true);
        Physics.IgnoreLayerCollision(9, 11, true);
        effects = gameObject.AddComponent<AudioSource>();
    }

    void Start() {
        var manager = ChapterManager.Instance;
        if (manager != null && manager.PendingStep >= 1) OpenDoorNow();
        if (exitPoint && retreatTo) {
            var along = retreatTo.position-exitPoint.position;
            along.y = 0;
            if (along.sqrMagnitude > 1f) {
                along.Normalize();
                var across = Vector3.Cross(Vector3.up, along);
                EndingSpill.Place(exitPoint.position + along * 4.1f + across * 1.45f);
            }
        }
    }

    void OpenDoorNow() {
        if (door == null) return;
        door.transform.localRotation *= Quaternion.Euler(door.rotateBy);
        door.transform.localPosition += door.moveBy;
        door.enabled = false;
    }

    void OnEvent(string id) {
        var say = ObjectiveManager.Instance;
        var player = FirstPersonController.Current;
        switch (id) {
            case "puerta":
                effects.PlayOneShot(Sounds.Screech("Chirrido", 2.5f), .8f);
                player?.Shake(.8f);
                say?.Say("El mecanismo chirrió. Lo oí por todo el túnel. Creo que las desperté.");
                break;
            case "tramo-1": StartSegment(0, 1f, 3); break;
            case "tramo-2": StartSegment(1, 1.15f, 1); break;
            case "tramo-3": StartSegment(2, 1.3f, 1); break;
            case "tramo-4": StartSegment(3, 1.45f, 1); break;
            case "bloqueo":
                blocker.Hunting = true;
                blocker.Ambush(blockerAt.position, player.transform.position);
                say?.Say("¡Otra masa me corta el paso! El antídoto (Q) puede detenerla.");
                break;
            case "salida":
                if (!ending) StartCoroutine(Ending());
                break;
        }
    }

    void StartSegment(int index, float pitch, float delay) {
        if(!chaseMusic) chaseMusic=FindAnyObjectByType<ThreatMusic>();
        segmentStarted=true; chasePitch=pitch; chaseMusic?.ScriptedPursuit(pitch);
        StartCoroutine(Release(index, delay));
    }

    IEnumerator Release(int index, float delay) {
        yield return new WaitForSeconds(delay);
        if (ending || FirstPersonController.Current == null) yield break;
        hunter.Hunting = true;
        hunter.Ambush(segmentStarts[index].position, FirstPersonController.Current.transform.position);
    }

    void Update() {
        var player = FirstPersonController.Current;
        if (segmentStarted && !ending && player != null && Random.value < Time.deltaTime * .8f) player.Shake(.12f * chasePitch);
    }

    IEnumerator Ending() {
        ending = true;
        var player = FirstPersonController.Current;
        var say = ObjectiveManager.Instance;
        player.InputLocked = true;
        hunter.Hunting = false;
        say.Say("Veo la luz del amanecer al otro lado. Salgo justo antes de que me alcance.");
        if (hunter.State != CreatureState.Dormant) {
            hunter.Teleport(exitPoint.position + (retreatTo.position - exitPoint.position).normalized * 4);
            hunter.Script(retreatTo.position);
            player.LookAt(hunter.transform.position + Vector3.up * 1.5f);
        }
        chaseMusic?.EndScriptedPursuit();
        yield return new WaitForSeconds(1.4f);
        say.Say("La vi retroceder con la luz. No puede seguirme afuera.");
        yield return new WaitForSeconds(5);
        if (!ChapterManager.TestMode) EndingOutcome.Record(EndingOutcome.Decide(true, EndingOutcome.Contaminated));
        StoryEvents.Raise("final");
    }
}
}
