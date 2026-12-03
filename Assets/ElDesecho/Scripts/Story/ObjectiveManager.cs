using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Un paso del guion dentro de una escena.
[Serializable]
public sealed class ObjectiveStep {
    [Tooltip("Texto del objetivo que se ve arriba en pantalla.")]
    [TextArea] public string objective;
    [Tooltip("Evento que completa el paso. Vacio = se completa al terminar sus frases.")]
    public string completeOn;
    [Tooltip("Cuantas veces debe ocurrir el evento (por ejemplo, 4 fotos).")]
    public int count = 1;
    [Tooltip("Frases que aparecen como subtitulos al empezar el paso.")]
    [TextArea] public string[] lines = new string[0];
    [Tooltip("Dialogo importante: el juego espera a que el jugador pulse continuar en cada frase.")]
    public bool dialogue;
    [Tooltip("Evento que se emite al empezar el paso (por ejemplo, para lanzar una secuencia).")]
    public string raiseOnStart;
    [Tooltip("Lugar que marca el indicador en pantalla. Vacio = sin marcador.")]
    public Transform marker;
    [Tooltip("Ruta del GPS: el indicador apunta al siguiente punto hasta llegar al ultimo.")]
    public Transform[] gpsRoute = new Transform[0];
    [Tooltip("Calidad de la senal del GPS (1 = perfecta, 0 = sin senal).")]
    [Range(0, 1)] public float gpsSignal = 1;
    [Tooltip("Al completarse: escena a cargar (vacio = seguir en esta).")]
    public string loadScene;
    public string loadSpawn;
    public string loadTitle;
    [Tooltip("Al completarse termina el capitulo con este titulo de cierre.")]
    public string completeChapterTitle;
    [Tooltip("Guardar punto de control al empezar este paso.")]
    public bool checkpoint;
    public string checkpointSpawn;
}

// Objetivos de la escena: muestra el objetivo actual, los subtitulos, los dialogos y el GPS,
// y avanza con los eventos de historia. Tambien coloca al jugador en su punto de aparicion.
public sealed class ObjectiveManager : MonoBehaviour {
    public List<ObjectiveStep> steps = new();
    public float gpsArrival = 3.5f;

    public static ObjectiveManager Instance { get; private set; }
    public int Index { get; private set; }
    public int Progress { get; private set; }
    public ObjectiveStep Current => Index < steps.Count ? steps[Index] : null;
    public int GpsIndex { get; private set; }
    public Transform GpsTarget => Current != null && GpsIndex < Current.gpsRoute.Length
        ? Current.gpsRoute[GpsIndex] : Current != null ? gpsFallback : null;
    public string GpsDestination => Current?.completeOn switch {
        "marcas" or "camara" or "puerta-vista" or "puerta-laboratorio" => "LAB03",
        "callejon" or "tapa" or "bajar" => "ACCESO",
        "salida" => "MANTENIMIENTO",
        "conducto" => "CONDUCTO",
        "puerta-reforzada" or "puerta-pesada" or "puerta" => "COMPUERTA",
        "tramo2" or "tramo3" or "tramo4" or "final" => "SALIDA",
        "vigilancia" => "VIGILANCIA",
        "sector-seco" => "SECTOR SECO",
        "sector-vapor" => "SECTOR VAPOR",
        "plano" => "PLANO",
        "suministros" => "SUMINISTROS",
        _ => "OBJETIVO"
    };
    Transform gpsFallback;

    GpsCorridorRoute gpsNavigation;
    bool gpsInitialized, guideKnown, hasGuide;
    Transform gpsLeg, gpsDoor;
    Transform[] labApproaches;
    Vector3 guideFrom, guidePoint;
    float guideLength, guideAt, futureLabLength = -1f;

    Transform FindGpsTrigger(string id) {
        foreach(var root in gameObject.scene.GetRootGameObjects())
            foreach(var trigger in root.GetComponentsInChildren<StoryTrigger>(true))
                if(trigger.eventId==id) return trigger.transform;
        return null;
    }

    void PrepareGps(ObjectiveStep step) {
        guideKnown=false;
        futureLabLength=-1f;
        gpsLeg=null;
        if(step==null) return;
        if(!gpsInitialized) {
            gpsInitialized=true;
            gpsNavigation=GpsCorridorRoute.For(gameObject.scene);
            if(gameObject.scene.name=="P1_Alcantarilla") {
                labApproaches=new[]{FindGpsTrigger("marcas"),FindGpsTrigger("camara"),FindGpsTrigger("puerta-vista")};
                foreach(var s in steps) if(s.completeOn=="puerta-laboratorio") { gpsDoor=s.marker; break; }
            }
        }
        if(gpsNavigation==null) return;
        int labLeg=LabLeg(step.completeOn);
        gpsLeg=labApproaches!=null && labLeg>=0 ? labApproaches[labLeg] : null;
        // Follow the duct through to its trigger, rather than point back to the entrance after crawling inside.
        if(step.completeOn=="conducto") gpsLeg=FindGpsTrigger("conducto");
        if(!gpsLeg) gpsLeg=step.marker ? step.marker :
            (step.gpsRoute.Length>0 ? step.gpsRoute[step.gpsRoute.Length-1] : gpsFallback);
    }

    static int LabLeg(string step)=>step switch {"marcas"=>0,"camara"=>1,"puerta-vista"=>2,_=>-1};

    // The radar points to a physically reachable bend, not a transform beyond a wall.
    public bool TryGetGpsGuide(Vector3 from,out Vector3 target,out float distance) {
        target=default; distance=0f;
        if(Current==null || !GpsTarget) return false;
        if(gpsNavigation==null) {
            if(!GpsTarget) return false;
            target=GpsTarget.position;
            distance=GpsDistance(from);
            return true;
        }
        if(!gpsLeg) return false;
        if(!Application.isPlaying) Physics.SyncTransforms();
        var moved=from-guideFrom; moved.y=0f;
        float elapsed=Time.unscaledTime-guideAt;
        if(!Application.isPlaying || !guideKnown || elapsed>=.6f || (elapsed>=.20f && moved.sqrMagnitude>=.16f)) {
            guideKnown=true;
            guideAt=Time.unscaledTime;
            guideFrom=from;
            hasGuide=gpsNavigation.Find(from,gpsLeg,out guidePoint,out guideLength);
            int leg=LabLeg(Current.completeOn);
            if(hasGuide && labApproaches!=null && leg>=0 && gpsDoor) {
                if(futureLabLength<0f) {
                    futureLabLength=0f;
                    var stop=gpsLeg;
                    for(int i=leg+1;i<=labApproaches.Length;i++) {
                        var later=i<labApproaches.Length ? labApproaches[i] : gpsDoor;
                        if(!later || !gpsNavigation.Find(stop.position,later,out _,out float meters)) continue;
                        futureLabLength+=meters;
                        stop=later;
                    }
                }
                guideLength+=futureLabLength;
            }
        }
        target=guidePoint;
        distance=guideLength;
        return hasGuide;
    }



    Transform GpsFallback(ObjectiveStep step) {
        // The route is guidance only. It never completes a step or opens a door.
        switch (step.completeOn) {
            case "callejon": case "tapa": case "bajar": case "puerta-laboratorio":
            case "salida": case "plano": case "conducto": case "vigilancia": case "suministros":
            case "puerta-reforzada": case "sector-seco": case "sector-vapor": case "puerta-pesada":
            case "puerta": case "tramo2": case "tramo3": case "tramo4": case "final":
                if (step.marker != null) return step.marker;
                var id = step.completeOn == "final" ? "salida" : step.completeOn;
                foreach (var trigger in FindObjectsByType<StoryTrigger>(FindObjectsSortMode.None))
                    if (trigger.eventId == id) return trigger.transform;
                foreach (var action in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                    if (action.eventId == id) return action.transform;
                break;
        }
        return null;
    }
    public string Subtitle => queue.Count > 0 ? queue[0].text : null;
    public bool InDialogue => queue.Count > 0 && queue[0].blocking;
    public bool DialoguePending => queue.Exists(l => l.blocking);
    public float ObjectiveShownAt { get; private set; }
    public IReadOnlyList<string> History => history;

    struct Line { public string text; public bool blocking; }
    readonly List<Line> queue = new();
    readonly List<string> history = new();
    float lineUntil;
    bool waitingForLines;

    void Awake() => Instance = this;
    void OnEnable() => StoryEvents.Raised += OnEvent;
    void OnDisable() => StoryEvents.Raised -= OnEvent;
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start() {
        var manager = ChapterManager.Instance;
        string spawn = manager != null ? manager.PendingSpawn : null;
        var player = FindFirstObjectByType<FirstPersonController>();
        SpawnPoint chosen = null;
        foreach (var p in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.InstanceID))
            if (chosen == null || p.id == spawn) chosen = p;
        if (player != null && chosen != null) player.PlaceAt(chosen.transform);
        int first = manager != null ? Mathf.Clamp(manager.PendingStep, 0, Mathf.Max(0, steps.Count - 1)) : 0;
        StoryEvents.Raise("reanudar:" + first);
        Begin(first);
    }

    public bool Waiting(string id) => Current != null && !string.IsNullOrEmpty(id) && Current.completeOn == id && !InDialogue;

    // Anade una frase a la cola de subtitulos. "blocking" = dialogo que espera a que el jugador continue.
    public void Say(string text, bool blocking = false) {
        if (string.IsNullOrEmpty(text)) return;
        if (queue.Count == 0) lineUntil = Time.time + LineTime(text);
        queue.Add(new Line { text = text, blocking = blocking });
        history.Add(text);
        if (history.Count > 14) history.RemoveAt(0);
    }

    // Continuar: pasa a la siguiente frase (E, clic o boton USAR).
    public void Advance() {
        if (queue.Count == 0) return;
        queue.RemoveAt(0);
        if (queue.Count > 0) lineUntil = Time.time + LineTime(queue[0].text);
    }

    static float LineTime(string text) {
        float intended = Mathf.Max(3.5f, text.Length * .07f);
        var clip = ProtagonistNarrationClips.Load(text);
        return clip ? Mathf.Max(intended, clip.length + .15f) : intended;
    }

    void Begin(int index) {
        Index = index;
        Progress = 0;
        GpsIndex = 0;
        gpsFallback = null;
        var step = Current;
        if (step == null) { PrepareGps(null); return; }
        gpsFallback = step.gpsRoute.Length == 0 ? GpsFallback(step) : null;
        PrepareGps(step);
        ObjectiveShownAt = Time.time;
        // Un dialogo importante empieza ya: las frases sueltas que quedaban pendientes se descartan.
        if (step.dialogue) queue.RemoveAll(l => !l.blocking);
        foreach (var line in step.lines) Say(line, step.dialogue);
        if (step.dialogue && queue.Count > 0) lineUntil = Time.time + LineTime(queue[0].text);
        waitingForLines = string.IsNullOrEmpty(step.completeOn);
        if (step.checkpoint && ChapterManager.Instance != null)
            ChapterManager.Instance.Checkpoint(SceneManager.GetActiveScene().name, step.checkpointSpawn, index);
        if (!string.IsNullOrEmpty(step.raiseOnStart)) StoryEvents.Raise(step.raiseOnStart);
    }

    void OnEvent(string id) {
        if (Current == null || string.IsNullOrEmpty(id) || Current.completeOn != id) return;
        Progress++;
        if (Progress < Mathf.Max(1, Current.count)) return;
        Complete();
    }

    void Complete() {
        var done = Current;
        var manager = ChapterManager.Instance;
        if (!string.IsNullOrEmpty(done.completeChapterTitle) && manager != null) {
            Index = steps.Count;
            manager.CompleteChapter(done.completeChapterTitle);
            return;
        }
        if (!string.IsNullOrEmpty(done.loadScene) && manager != null) {
            Index = steps.Count;
            manager.Transition(done.loadScene, done.loadSpawn, done.loadTitle);
            return;
        }
        Begin(Index + 1);
    }

    void Update() {
        if (queue.Count > 0 && !queue[0].blocking && Time.time >= lineUntil) Advance();
        if (waitingForLines && queue.Count == 0) {
            waitingForLines = false;
            Complete();
        }
        var player = FirstPersonController.Current;
        var target = GpsTarget;
        if (player != null && target != null && GpsIndex < Current.gpsRoute.Length - 1) {
            var flat = target.position - player.transform.position;
            flat.y = 0;
            // Advance at the bend, not several metres before it across the wall.
            if (flat.sqrMagnitude <= Mathf.Min(gpsArrival, 1.45f) * Mathf.Min(gpsArrival, 1.45f)) GpsIndex++;
        }
    }

    // Distancia que falta por la ruta del GPS, sumando los tramos restantes.
    public float GpsDistance(Vector3 from) {
        if (Current == null || GpsTarget == null) return 0;
        float total = Vector3.Distance(Flat(from), Flat(GpsTarget.position));
        for (int i = GpsIndex; i < Current.gpsRoute.Length - 1; i++)
            total += Vector3.Distance(Flat(Current.gpsRoute[i].position), Flat(Current.gpsRoute[i + 1].position));
        return total;
    }

    static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
}
}
