using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Pista no diegetica: empieza al caminar, sigue al detenerse un momento y cede al leer o usar algo.
public sealed class ExplorationScore : MonoBehaviour {
    const float NominalVolume = .26f;
    static ExplorationScore instance;
    AudioSource source;
    FirstPersonController trackedPlayer;
    CharacterController movement;
    ObjectiveManager reading;
    bool opened, paused, walkedHere;
    float taskUntil;

    void OnEnable() {
        instance = this;
        SceneManager.activeSceneChanged += ChangedScene;
    }

    void OnDisable() {
        SceneManager.activeSceneChanged -= ChangedScene;
        if (instance == this) instance = null;
        if (source) source.Stop();
    }

    void ChangedScene(Scene previous, Scene next) {
        walkedHere = false;
        reading = null;
        taskUntil = 0;
        trackedPlayer = null;
        movement = null;
        if (next.name == Chapters.MenuScene || next.name == "E_Epilogo") {
            if (source) source.Stop();
            opened = paused = false;
        } else PauseScore();
    }

    public static void BeginTask(bool hasText) {
        if (!instance) return;
        instance.taskUntil = Mathf.Max(instance.taskUntil, Time.unscaledTime + .85f);
        if (hasText) instance.reading = ObjectiveManager.Instance;
        instance.PauseScore();
    }

    void PauseScore() {
        if (!opened || paused || !source) return;
        source.Pause();
        paused = true;
    }

    void LateUpdate() {
        if (ChapterManager.TestMode) return;
        var player = FirstPersonController.Current;
        var manager = ChapterManager.Instance;
        var objectives = ObjectiveManager.Instance;
        if (reading && (reading != objectives || string.IsNullOrEmpty(reading.Subtitle))) reading = null;
        bool task = Time.unscaledTime < taskUntil || reading ||
                    (objectives && objectives.DialoguePending);
        if (!player || !manager || manager.Busy || Time.timeScale <= 0f ||
            player.InputLocked || player.Trapped || player.Hidden || task) {
            PauseScore();
            return;
        }
        if (trackedPlayer != player) {
            trackedPlayer = player;
            movement = player.GetComponent<CharacterController>();
        }
        if (!walkedHere && movement) {
            Vector3 v = movement.velocity;
            walkedHere = v.x * v.x + v.z * v.z > .05f;
        }
        if (!walkedHere) return;
        if (!source) {
            var audio = Resources.Load<AudioClip>("Audio/ExploracionBucle");
            if (!audio) return;
            source = gameObject.AddComponent<AudioSource>();
            source.clip = audio;
            source.spatialBlend = 0;
            source.playOnAwake = false;
            source.loop = true;
        }
        if (!opened) {
            source.volume = 0;
            source.Play();
            opened = true;
        } else if (paused) {
            source.volume = 0;
            source.UnPause();
        }
        paused = false;
        source.volume = Mathf.MoveTowards(source.volume, NominalVolume * ThreatMusic.ExplorationGain, Time.unscaledDeltaTime * .85f);
    }
}
}
