using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Ecos espaciados solo para los tramos de alcantarilla; no alimentan la IA de ruido.
public sealed class SewerDistantAudio : MonoBehaviour {
    const float SilenceDistance = 12f, Volume = .29f;
    float nextStart, nextCreatureSearch;
    bool sewer;
    AudioSource echo;
    AudioClip clip;
    CreatureBrain creature;
    readonly System.Random timing = new();
    float Delay(float a, float b) => Mathf.Lerp(a, b, (float)timing.NextDouble());

    void OnEnable() => SceneManager.activeSceneChanged += ChangedScene;
    void OnDisable() => SceneManager.activeSceneChanged -= ChangedScene;
    void Start() => Bind(SceneManager.GetActiveScene());
    void ChangedScene(Scene previous, Scene next) => Bind(next);

    void Bind(Scene scene) {
        sewer = scene.name is "P1_Alcantarilla" or "C2_TresCaminos" or "C3_Investigacion" or "C4_PuertaSalida";
        creature = null;
        nextCreatureSearch = 0;
        nextStart = Time.time + Delay(14f, 22f);
        if (echo) echo.Stop();
    }

    void Update() {
        if (!sewer || Time.timeScale <= 0) return;
        var player = FirstPersonController.Current;
        if (!player || player.InputLocked || ChapterManager.Instance == null || ChapterManager.Instance.Busy) {
            if (echo && echo.isPlaying) echo.Stop();
            return;
        }
        if (!creature && Time.time >= nextCreatureSearch) {
            creature = FindAnyObjectByType<CreatureBrain>();
            nextCreatureSearch = Time.time + 1f;
        }
        bool close = creature && creature.isActiveAndEnabled && creature.State != CreatureState.Dormant &&
            (player.transform.position - creature.transform.position).sqrMagnitude <= SilenceDistance * SilenceDistance;
        if (close) {
            if (echo && echo.isPlaying) {
                echo.volume = Mathf.MoveTowards(echo.volume, 0, Time.deltaTime * 1.45f);
                if (echo.volume <= .002f) echo.Stop();
            }
            nextStart = Mathf.Max(nextStart, Time.time + 9f);
            return;
        }
        if (Time.time < nextStart || (echo && echo.isPlaying)) return;
        nextStart = Time.time + Delay(26f, 42f);
        if (!clip) clip = Resources.Load<AudioClip>("Creature/AlcantarillaEco");
        if (!clip) return;
        if (!echo) {
            echo = gameObject.AddComponent<AudioSource>();
            echo.playOnAwake = false;
            echo.spatialBlend = 0;
            echo.loop = false;
        }
        echo.clip = clip;
        echo.volume = Volume;
        echo.Play();
    }
}
}
