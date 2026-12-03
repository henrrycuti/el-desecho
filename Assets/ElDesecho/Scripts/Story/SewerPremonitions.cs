using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
[DefaultExecutionOrder(50)]
public sealed class SewerPremonitions : MonoBehaviour {
    public const string FilmResource = "Story/PremonitionFilm";
    public const string ShadowResource = "Story/PremonitionShadow";
    public const string SmileResource = "Story/PremonitionSmile";
    public const string FirstLine = "¿Qué fue eso?… Sentí que ya había estado aquí.";
    public const float FilmSeconds = .650f, FadeInSeconds = .100f, FadeOutAt = .500f;
    public const string RoarResource = "Story/PremonitionRoar";
    public const float RoarAt = FadeInSeconds;
    static readonly string[] imagePaths = {
        SmileResource, "Story/PremonitionSwarm", "Story/PremonitionRed", "Story/PremonitionGreen"
    };

    public sealed class ImageDeck {
        readonly System.Random rng;
        readonly int[] images;
        int cursor, previous = -1;
        public ImageDeck(int count, int? seed = null) {
            if (count < 1) throw new System.ArgumentOutOfRangeException(nameof(count));
            images = new int[count];
            rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            cursor = count;
        }
        public int Next() {
            if (cursor >= images.Length) {
                for (int i = 0; i < images.Length; i++) images[i] = i;
                for (int i = images.Length-1; i > 0; i--) {
                    int j = rng.Next(i+1);
                    (images[i], images[j]) = (images[j], images[i]);
                }
                if (images.Length > 1 && images[0] == previous) {
                    int j = rng.Next(1,images.Length);
                    (images[0], images[j]) = (images[j], images[0]);
                }
                cursor = 0;
            }
            return previous = images[cursor++];
        }
    }
    public static Texture2D[] LoadImages() {
        var available = new List<Texture2D>(imagePaths.Length);
        foreach(var path in imagePaths) {
            var texture = Resources.Load<Texture2D>(path);
            if (texture) available.Add(texture);
        }
        return available.ToArray();
    }
    public static bool ShouldPlayRoar(bool alreadyPlayed,float time) =>
        !alreadyPlayed && time >= RoarAt && time < FilmSeconds;
    public const float MinimumRestSeconds = 11f;
    static readonly float[] noBeats = System.Array.Empty<float>();
    static readonly float[] sewerEntranceBeats = { 2.8f, 22f };
    static readonly float[] forkBeats = { 3.5f };
    static readonly float[] mazeBeats = { 2.8f, 19f, 37f };
    static readonly float[] onwardBeats = { 4f, 23f };
    static readonly float[] finaleBeats = { 6f };

    public static IReadOnlyList<float> ScheduleFor(string name) {
        if (name == "P1_Alcantarilla") return sewerEntranceBeats;
        if (name == RouteCampaign.ForkScene) return forkBeats;
        if (name == "C2_TresCaminos" || (name?.StartsWith("C2_Ruta_",System.StringComparison.Ordinal) ?? false))
            return mazeBeats;
        if (name == "C3_Investigacion" || name == "C4_PuertaSalida" ||
            (name?.StartsWith("C3_Ruta_",System.StringComparison.Ordinal) ?? false) ||
            (name?.StartsWith("C4_Ruta_",System.StringComparison.Ordinal) ?? false))
            return onwardBeats;
        if (name == "C5_LuzDelDia" || (name?.StartsWith("C5_Ruta_",System.StringComparison.Ordinal) ?? false))
            return finaleBeats;
        return noBeats;
    }

    readonly HashSet<string> shown = new();
    Material film;
    Texture2D shadow, activeImage;
    Texture2D[] images;
    ImageDeck imageDeck;
    AudioClip roarClip;
    AudioSource roar;
    bool playedRoar;
    AudioSource voice;
    string scene, current, subtitle;
    IReadOnlyList<float> schedule = noBeats;
    int nextBeat;
    float safeSeconds, readyAt, played, lineLeft, dangerCheckAt;
    bool recentDanger;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install() {
        var g = new GameObject("Premoniciones");
        DontDestroyOnLoad(g);
        g.AddComponent<SewerPremonitions>();
    }

    void Awake() {
        shadow = Resources.Load<Texture2D>(ShadowResource);
        images = LoadImages();
        if (images.Length > 0) imageDeck = new ImageDeck(images.Length);
        roarClip = Resources.Load<AudioClip>(RoarResource);
        var shader = Resources.Load<Shader>(FilmResource);
        if (shader && (shadow || images.Length > 0)) film = new Material(shader);
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        voice.volume = .68f;
        roar = gameObject.AddComponent<AudioSource>();
        roar.playOnAwake = false;
        roar.spatialBlend = 0f; // A remembered sound, not a position in the level.
        roar.clip = roarClip;
        roar.volume = .79f;
    }

    void OnEnable() {
        SceneManager.sceneLoaded += Loaded;
        StoryEvents.Raised += Story;
    }

    void OnDisable() {
        SceneManager.sceneLoaded -= Loaded;
        StoryEvents.Raised -= Story;
    }

    void OnDestroy() { if (film) Destroy(film); }

    void Loaded(Scene next, LoadSceneMode mode) {
        if (mode == LoadSceneMode.Additive) return;
        scene = next.name;
        current = subtitle = null;
        voice.Stop();
        roar.Stop();
        dangerCheckAt = 0;
        recentDanger = false;
        if (scene == "Menu") { shown.Clear(); readyAt = 0f; }
        schedule = ChapterManager.TestMode ? noBeats : ScheduleFor(scene);
        nextBeat = 0;
        safeSeconds = 0f;
        SkipSeen();
    }

    void SkipSeen() {
        while (nextBeat < schedule.Count && shown.Contains(scene + "/" + nextBeat)) nextBeat++;
    }

    void Story(string storyEvent) {
        // This authored milestone can bring the next beat forward, never through a chase.
        if (scene == "C3_Investigacion" && storyEvent == "vigilancia" && nextBeat < schedule.Count)
            safeSeconds = Mathf.Max(safeSeconds, schedule[nextBeat] - 1.2f);
    }

    public static bool Allowed(bool paused, bool locked, bool hidden, bool cinematic, bool dialogue, bool pursued) =>
        !paused && !locked && !hidden && !cinematic && !dialogue && !pursued;

    void Update() {
        if (!film || (nextBeat >= schedule.Count && current == null && subtitle == null)) return;
        var player = FirstPersonController.Current;
        var director = ChapterManager.Instance;
        var objective = ObjectiveManager.Instance;
        bool cinematic = !director || director.Busy || director.Fade > .04f;
        bool blockingDialogue = objective && objective.InDialogue;
        bool verbal = objective && !string.IsNullOrEmpty(objective.Subtitle);
        var now = Time.time;
        if (now >= dangerCheckAt || current != null) {
            dangerCheckAt = now + .2f;
            recentDanger = false;
            // Stop the cut as soon as a chase begins, regardless of distance.
            if (player) foreach (var c in FindObjectsByType<CreatureBrain>(FindObjectsSortMode.None)) {
                if (c.gameObject.scene != player.gameObject.scene) continue;
                if (c.State == CreatureState.Chase || c.State == CreatureState.Scripted ||
                    (c.State != CreatureState.Dormant && (c.transform.position - player.transform.position).sqrMagnitude < 49f)) {
                    recentDanger = true;
                    break;
                }
            }
        }
        bool allowed = player && Allowed(Time.timeScale <= 0f, player.InputLocked || player.Trapped, player.Hidden, cinematic, blockingDialogue, recentDanger);
        if (!allowed) {
            if (current != null || subtitle != null) { current = subtitle = null; voice.Stop(); roar.Stop(); }
            return;
        }
        if (subtitle != null) {
            lineLeft -= Time.deltaTime;
            if (lineLeft <= 0) subtitle = null;
        }
        if (current != null) {
            played += Time.deltaTime;
            if (ShouldPlayRoar(playedRoar, played)) {
                playedRoar = true;
                if (roarClip) roar.Play();
            }
            if (played >= FilmSeconds) {
                string id = current;
                current = null;
                // Short phrases only on key beats so the films don't slow the player.
                var opening = id == "P1_Alcantarilla/0";
                var repeat = id == "C3_Investigacion/0";
                if (opening || repeat) {
                    subtitle = opening ? FirstLine : "Otra vez esa sombra. No era un recuerdo.";
                    var clip = Resources.Load<AudioClip>("Audio/Next/Premonition-" + (opening ? "entrada" : "vigilancia"));
                    if (clip) voice.PlayOneShot(clip);
                    lineLeft = clip ? Mathf.Max(3.2f, clip.length) : 3.2f;
                }
            }
        }
        // Advance only where there is room for the cut; a dialogue cannot age out a beat.
        if (current != null || subtitle != null || verbal || nextBeat >= schedule.Count) return;
        safeSeconds += Time.deltaTime;
        if (now < readyAt || safeSeconds < schedule[nextBeat]) return;
        activeImage = imageDeck != null ? images[imageDeck.Next()] : null;
        playedRoar = false;
        current = scene + "/" + nextBeat;
        shown.Add(current);
        nextBeat++;
        SkipSeen();
        readyAt = now + FilmSeconds + MinimumRestSeconds;
        played = 0f;
    }

    public static float ImageZoom(float t) =>
        Mathf.Lerp(1f,1.15f,Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t / FadeOutAt)));

    public static float FilmOpacity(float t) {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / FadeInSeconds))
            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - FadeOutAt) / (FilmSeconds - FadeOutAt))));
    }

    public static void SetupFilm(Material material, Texture shadow, float elapsed, float aspect, bool fullImage=false) {
        material.SetTexture("_Shadow", shadow);
        material.SetFloat("_Amount", FilmOpacity(elapsed));
        material.SetFloat("_ImagePush", fullImage ? ImageZoom(elapsed) : 1f);
        material.SetFloat("_Elapsed", elapsed);
        material.SetFloat("_Aspect", aspect);
        material.SetFloat("_ImageAspect", fullImage && shadow ? (float)shadow.width / Mathf.Max(1,shadow.height) : 0f);
    }

    void OnGUI() {
        if (Event.current.type != EventType.Repaint || Time.timeScale <= 0f) return;
        if (current != null && film) {
            int previous = GUI.depth;
            GUI.depth = -70;
            SetupFilm(film, activeImage ? activeImage : shadow, played, (float)Screen.width / Mathf.Max(1, Screen.height), activeImage != null);
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, film);
            GUI.depth = previous;
        } else if (subtitle != null && string.IsNullOrEmpty(ObjectiveManager.Instance?.Subtitle)) {
            Hud.DrawReadableSubtitle(subtitle, false, false, Ui.Scale);
        }
    }
}
}
