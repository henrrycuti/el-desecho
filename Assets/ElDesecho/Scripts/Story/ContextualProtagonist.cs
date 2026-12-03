using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
public sealed class ContextualProtagonist : MonoBehaviour {
    static readonly Dictionary<string,(string line,string clip)> Lines = new() {
        { "callejon", ("Ese portón estaba abierto en la foto.", "Alley") },
        { "tapa", ("Pesa más de lo que parece. Ya casi.", "Manhole") },
        { "marcas", ("Esas marcas no las dejó una herramienta.", "Marks") },
        { "camara", ("La cámara sigue encendida. ¿Quién está mirando?", "SecurityCamera") },
        { "puerta-vista", ("Aquí termina el túnel. Lo que sea que pasó, empezó ahí.", "LabDoor") },
        { "foto", ("Una más. La foto tiene que salir enfocada.", "LabPhoto") },
        { "ataque-fin", ("Respira. Ponte de pie.", "AfterAttack") },
        { "gafas-usadas", ("Ya veo... Ojalá no me vea él.", "GogglesFirst") },
        { "salida-laboratorio", ("No voy a volver por ese pasillo.", "LabExit") },
        { "piedra-distrajo", ("Se fue para allá. Ahora.", "CreatureDistracted") },
        { "conducto-entrada", ("Por ahí no voy a poder correr. Despacio.", "Vent") },
        { "vigilancia", ("Esa imagen es de aquí. La compuerta está cerca.", "MonitorRoom") },
        { "adrenalina-usada", ("Vamos. Un poco más rápido.", "Adrenaline") },
        { "antidoto-recogido", ("Si esto funciona, me compra unos segundos.", "AntidotePickup") },
        { "antidoto-usado", ("Cayó. No te quedes mirando.", "AntidoteUsed") },
        { "sector-vapor", ("El vapor se corta. Espero y cruzo.", "Steam") },
        { "tramo-4", ("Hay luz al fondo. No pares.", "LastTurn") }
    };
    readonly HashSet<string> heard = new();
    AudioSource voice;
    string pending, current, displayedStoryLine;
    bool playingStoryLine;
    float pendingUntil, subtitleUntil, nextLine;

    void Awake() {
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0;
        voice.volume = .8f;
    }

    void OnEnable() { StoryEvents.Raised += Queue; SceneManager.sceneLoaded += Loaded; }
    void OnDisable() { StoryEvents.Raised -= Queue; SceneManager.sceneLoaded -= Loaded; }

    void Loaded(Scene scene, LoadSceneMode mode) {
        pending = current = displayedStoryLine = null;
        playingStoryLine = false;
        voice.Stop();
        if (scene.name == "Menu") heard.Clear();
        if (scene.name == "C2_TresCaminos" && ChapterManager.Instance.PendingStep == 0)
            Queue("salida-laboratorio");
    }

    void Queue(string id) {
        if (ChapterManager.TestMode || !Lines.ContainsKey(id) || heard.Contains(id)) return;
        if (current != null || pending == id) return;
        pending = id;
        pendingUntil = Time.unscaledTime + 8f;
    }

    void Update() {
        if (UpdateStoryVoice()) return;
        if (current != null && Time.unscaledTime >= subtitleUntil) current = null;
        if (pending == null) return;
        if (Time.unscaledTime >= pendingUntil) { pending = null; return; }
        var player = FirstPersonController.Current;
        if (!player || player.Hidden || player.InputLocked || Time.timeScale == 0 ||
            ChapterManager.Instance.Busy || !string.IsNullOrEmpty(ObjectiveManager.Instance?.Subtitle) ||
            Time.unscaledTime < nextLine) return;
        foreach (var creature in FindObjectsByType<CreatureBrain>(FindObjectsSortMode.None))
            if (creature.State != CreatureState.Dormant &&
                (creature.transform.position-player.transform.position).sqrMagnitude < 36f) return;
        var id = pending;
        pending = null;
        heard.Add(id);
        var (line,key) = Lines[id];
        current = line;
        var clip = Resources.Load<AudioClip>("Audio/Next/" + key);
        if (clip) voice.PlayOneShot(clip);
        subtitleUntil = Time.unscaledTime + (clip ? Mathf.Max(2.2f,clip.length) : 2.7f);
        nextLine = Time.unscaledTime + 9f;
    }

    bool UpdateStoryVoice() {
        if (ChapterManager.TestMode || Time.timeScale == 0) return false;
        var subtitle = ObjectiveManager.Instance?.Subtitle;
        if (subtitle == displayedStoryLine) return playingStoryLine;
        displayedStoryLine = subtitle;
        if (playingStoryLine) voice.Stop();
        playingStoryLine = false;
        var clip = ProtagonistNarrationClips.Load(subtitle);
        if (!clip) return false;
        voice.Stop();
        current = null;
        voice.PlayOneShot(clip);
        playingStoryLine = true;
        return true;
    }

    void OnGUI() {
        if (current == null || Time.timeScale == 0 || !string.IsNullOrEmpty(ObjectiveManager.Instance?.Subtitle)) return;
        Hud.DrawReadableSubtitle(current, false, false, Ui.Scale);
    }
}
}
