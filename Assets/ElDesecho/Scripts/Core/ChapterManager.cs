using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElDesecho {
// Controla capitulos, guardado y transiciones: fundido a negro, titulo del capitulo y carga de escena.
// Existe una sola instancia durante todo el juego.
public sealed class ChapterManager : MonoBehaviour {
    const float FadeTime = .7f, TitleTime = 3.2f;

    public static ChapterManager Instance { get; private set; }
    public static bool TestMode { get; private set; }
    public float Fade { get; private set; } = 1;
    public Color FadeColor { get; private set; } = Color.black;
    public bool Busy { get; private set; }
    public int Chapter { get; private set; }
    public string PendingSpawn { get; private set; }
    public int PendingStep { get; private set; }
    public int TimesCaught { get; private set; }

    public StoryRoute SelectedRoute { get; private set; }
    void OnEnable() => StoryEvents.Raised += OnRouteChoice;
    void OnDisable() => StoryEvents.Raised -= OnRouteChoice;
    void OnRouteChoice(string id) {
        var route=RouteCampaign.FromChoice(id);
        if(route==StoryRoute.Unselected || Busy || TestMode || SelectedRoute!=StoryRoute.Unselected || !RouteCampaign.CanChooseAt(Chapter) ||
            SceneManager.GetActiveScene().name!=RouteCampaign.ForkScene) return;
        var target=RouteCampaign.Resolve(Chapter,route);
        if(target.firstScene!=RouteCampaign.Scene(route,Chapter))return;
        SelectedRoute=route;
        Transition(target.firstScene,target.spawn);
    }

    string title, subtitle;
    float titleUntil, fadeTarget;
    AudioSource openingSfx;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() {
        var go = new GameObject("Gestor de capitulos");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<ChapterManager>();
        go.AddComponent<SewerDistantAudio>();
        go.AddComponent<ExplorationScore>();
        go.AddComponent<ContextualProtagonist>();
        TestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "-elDesechoTest") >= 0;
        if (TestMode) go.AddComponent<AutoPlaytest>();
    }

    void Start() => fadeTarget = 0;

    // Un solo fundido a la vez: Update mueve Fade hacia el objetivo actual.
    void Update() => Fade = Mathf.MoveTowards(Fade, fadeTarget, Time.unscaledDeltaTime / FadeTime);

    public void NewGame() {
        SaveGame.Clear();
        Equipment.Reset();
        EndingOutcome.ResetAttempt();
        SelectedRoute = StoryRoute.Unselected;
        Chapter = 0;
        var first = Chapters.All[0];
        Go(first.firstScene, first.spawn, 0, first.title, "", true);
    }

    public void Continue() {
        var save = SaveGame.Load();
        if (save == null) { NewGame(); return; }
        EndingOutcome.ResetAttempt();
        Chapter = save.chapter;
        SelectedRoute = save.route;
        Equipment.Restore(save);
        if(save.chapter==Chapters.All.Length-1 && save.route!=StoryRoute.Unselected) EndingOutcome.LoadLast();
        var chapter = RouteCampaign.Resolve(save.chapter,save.route,TestMode);
        if (!TestMode && save.chapter==RouteCampaign.First && save.route==StoryRoute.Unselected &&
            RouteCampaign.EarlyRoutesAvailable && save.scene==Chapters.All[RouteCampaign.First].firstScene) {
            // Old C2 checkpoints pointed to a sequence that required the interactable plan.
            // Keep equipment and the save itself; enter the original short escape corridor at its supply checkpoint.
            Go(chapter.firstScene,chapter.spawn,0,chapter.title,"Continuar");
        } else if (string.IsNullOrEmpty(save.scene)) {
            if (!chapter.Built) return;
            Go(chapter.firstScene, chapter.spawn, 0, chapter.title, "");
        } else {
            Go(save.scene, save.spawn, save.step, chapter.title, "Continuar");
        }
    }

    public static string NextChapterTitle() {
        var save = SaveGame.Load();
        return save == null ? null : RouteCampaign.Resolve(save.chapter,save.route,TestMode).title;
    }

    // Guarda un punto de control dentro del capitulo actual, con el equipo que se lleva en ese momento.
    public void Checkpoint(string scene, string spawn, int step) {
        var save = new SaveGame { chapter = Chapter, route = SelectedRoute, scene = scene, spawn = spawn, step = step };
        Equipment.Store(save);
        save.Store();
    }

    public void RememberToolPickup(string item) {
        if (TestMode || Busy || !Equipment.IsPersistentTool(item)) return;
        var saved = SaveGame.Load();
        if (saved != null && saved.chapter == Chapter && saved.scene == SceneManager.GetActiveScene().name &&
            Equipment.PreserveTool(saved, item)) saved.Store();
    }

    // Pasa a otra zona del mismo capitulo, con fundido y, si se indica, un titulo.
    public void Transition(string scene, string spawn, string titleCard = null) {
        Checkpoint(scene, spawn, 0);
        Go(scene, spawn, 0, titleCard, "");
    }

    // Termina un capitulo: guarda el siguiente y lo abre, o vuelve al menu si aun no esta construido.
    public void CompleteChapter(string closingTitle) {
        if (!TestMode && Chapter==RouteCampaign.First && SelectedRoute!=StoryRoute.Unselected &&
            SceneManager.GetActiveScene().name==RouteCampaign.Scene(SelectedRoute,Chapter)) {
            EndingOutcome.Record(RouteCampaign.Outcome(SelectedRoute));
            Chapter=Chapters.All.Length-1;
            var epilogue=Chapters.All[Chapter];
            Checkpoint(epilogue.firstScene,epilogue.spawn,0);
            Go(epilogue.firstScene,epilogue.spawn,0,null,"");
            return;
        }
        if (!TestMode && Chapter==RouteCampaign.Last && SelectedRoute!=StoryRoute.Unselected &&
            SceneManager.GetActiveScene().name==RouteCampaign.Scene(SelectedRoute,Chapter))
            EndingOutcome.Record(RouteCampaign.Outcome(SelectedRoute));
        Chapter = Mathf.Min(Chapter + 1, Chapters.All.Length - 1);
        var next = RouteCampaign.Resolve(Chapter,SelectedRoute,TestMode);
        var save = new SaveGame { chapter = Chapter, route = SelectedRoute, scene = next.firstScene, spawn = next.spawn, step = 0 };
        Equipment.Store(save);
        save.Store();
        if (next.Built) Go(next.firstScene, next.spawn, 0, next.title, closingTitle);
        else Go(Chapters.MenuScene, null, 0, closingTitle, next.title + " - proximamente");
    }

    // El Deshecho atrapo al jugador: vuelve al ultimo punto de control con el equipo que tenia alli.
    public void Caught(string reason = "El Deshecho te encontro", bool black = false) {
        if (Busy) return;
        TimesCaught++;
        EndingOutcome.ResetAttempt();
        var save = SaveGame.Load();
        string scene = save != null && !string.IsNullOrEmpty(save.scene) ? save.scene : SceneManager.GetActiveScene().name;
        if (save != null) Equipment.Restore(save);
        FadeColor = black ? Color.black : new Color(.25f, 0, 0);
        Go(scene, save?.spawn, save?.step ?? 0, reason, "Vuelves al ultimo punto seguro");
    }

    public void ToMenu() => Go(Chapters.MenuScene, null, 0, null, null);

    // Volver a ver el epilogo desde el menu cuando el juego ya se termino.
    public void PlayEpilogue() {
        EndingOutcome.LoadLast();
        Go(Chapters.All[^1].firstScene, null, 0, Chapters.All[^1].title, "");
    }

    public bool TryFinishCaughtByCreature() {
        if (Busy || TestMode || SceneManager.GetActiveScene().name != "C5_LuzDelDia") return false;
        EndingOutcome.Record(EndingOutcome.Decide(false,EndingOutcome.Contaminated));
        Go(Chapters.All[^1].firstScene, null, 0, null, "");
        return true;
    }

    void Go(string scene, string spawn, int step, string titleCard, string sub, bool openingAudio = false) {
        if (Busy) return;
        StartCoroutine(Load(scene, spawn, step, titleCard, sub, openingAudio));
    }

    IEnumerator Load(string scene, string spawn, int step, string titleCard, string sub, bool openingAudio) {
        Busy = true;
        if(!SaveGame.InMemoryQa)yield return FadeTo(1);
        Time.timeScale = 1;
        AudioListener.pause = false;
        PendingSpawn = spawn;
        PendingStep = step;
        if (!string.IsNullOrEmpty(titleCard)) {
            title = titleCard;
            subtitle = sub;
            titleUntil = Time.unscaledTime + (SaveGame.InMemoryQa ? 0 : TitleTime);
            if (openingAudio) PlayOpeningCue("Menu/PrologoEntrada", .60f);
        }
        bool androidRouteLoad = Application.platform == RuntimePlatform.Android &&
            (scene == RouteCampaign.ForkScene || scene.StartsWith("C2_Ruta_",StringComparison.Ordinal));
        if (androidRouteLoad)
            Debug.Log("ELDESECHO_ANDROID_ROUTE_LOAD_START from=" + SceneManager.GetActiveScene().name +
                " target=" + scene + " route=" + SelectedRoute);
        yield return SceneManager.LoadSceneAsync(scene);
        if (androidRouteLoad)
            Debug.Log("ELDESECHO_ANDROID_ROUTE_LOAD_DONE active=" + SceneManager.GetActiveScene().name +
                " target=" + scene);
        while (Time.unscaledTime < titleUntil) yield return null;
        FadeColor = Color.black;
        if(!SaveGame.InMemoryQa)yield return FadeTo(0);
        Busy = false;
        if (openingAudio && ObjectiveManager.Instance != null &&
            !string.IsNullOrEmpty(ObjectiveManager.Instance.Current?.objective))
            PlayOpeningCue("Menu/MisionEntrada", .40f);
    }

    void PlayOpeningCue(string key, float volume) {
        var cue = Resources.Load<AudioClip>(key);
        if (!cue) return;
        if (!openingSfx) {
            openingSfx = gameObject.AddComponent<AudioSource>();
            openingSfx.playOnAwake = false;
            openingSfx.spatialBlend = 0;
        }
        openingSfx.PlayOneShot(cue, volume);
    }

    IEnumerator FadeTo(float target) {
        fadeTarget = target;
        while (!Mathf.Approximately(Fade, target)) yield return null;
    }

    void OnGUI() {
        GUI.depth = -1000;
        bool showTitle = Time.unscaledTime < titleUntil;
        if (Fade <= 0 && !showTitle) return;
        var old = GUI.color;
        GUI.color = new Color(FadeColor.r, FadeColor.g, FadeColor.b, showTitle ? 1 : Fade);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
        if (!showTitle) return;
        int card = IllustratedTitleIndex(Chapter, title);
        if (card >= 0) {
            if (illustrationIndex != card) {
                illustration = Resources.Load<Texture2D>(card == 0
                    ? "Menu/PrologueTitleBackground" : "Menu/LaboratoryTitleBackground");
                illustrationIndex = card;
            }
            if (illustration) {
                DrawIllustratedTitle(card);
                return;
            }
        }
        float scale = Ui.Scale;
        var big = Ui.Label(Mathf.RoundToInt(40 * scale), TextAnchor.MiddleCenter, FontStyle.Bold);
        var small = Ui.Label(Mathf.RoundToInt(22 * scale), TextAnchor.MiddleCenter);
        float alpha = Mathf.Clamp01((titleUntil - Time.unscaledTime) / .6f) * Mathf.Clamp01((TitleTime - (titleUntil - Time.unscaledTime)) / .6f);
        GUI.color = new Color(1, 1, 1, alpha);
        GUI.Label(new Rect(0, Screen.height * .4f, Screen.width, 60 * scale), title.ToUpperInvariant(), big);
        if (!string.IsNullOrEmpty(subtitle)) GUI.Label(new Rect(0, Screen.height * .4f + 64 * scale, Screen.width, 40 * scale), subtitle, small);
        GUI.color = old;
    }

    Texture2D illustration;
    int illustrationIndex = -1;

    static int IllustratedTitleIndex(int chapter, string card) =>
        chapter >= 0 && chapter <= 1 &&
        string.Equals(card, Chapters.All[chapter].title, StringComparison.OrdinalIgnoreCase)
            ? chapter : -1;

    static Rect IllustratedTitlePanel(Rect safe, float scale, bool hasSubtitle, int card) {
        float width = Mathf.Min(safe.width * .90f, (card == 0 ? 565 : 790) * scale);
        float height = (hasSubtitle ? 105 : 78) * scale;
        return new Rect(safe.center.x - width / 2f,
            safe.y + safe.height * (card == 0 ? .28f : .22f) - height / 2f, width, height);
    }

    void DrawIllustratedTitle(int card) {
        float remaining = titleUntil - Time.unscaledTime;
        float fadeIn = Mathf.Clamp01((TitleTime - remaining) / .45f);
        float opacity = fadeIn * Mathf.Clamp01(remaining / .55f);
        var original = GUI.color;
        GUI.color = new Color(1, 1, 1, opacity);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height),
            illustration, ScaleMode.ScaleAndCrop);
        GUI.color = original;

        Rect safe = Screen.safeArea;
        safe.y = Screen.height - safe.yMax;
        float scale = Ui.Scale;
        bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
        Rect panel = IllustratedTitlePanel(safe, scale, hasSubtitle, card);
        Ui.Fill(panel, new Color(.018f, .014f, .017f, .94f * opacity));
        float accentWidth = Mathf.Min(96 * scale, panel.width * .2f);
        Ui.Fill(new Rect(panel.center.x - accentWidth / 2f, panel.y, accentWidth, 3 * scale),
            new Color(.65f, .13f, .11f, opacity));

        string headline = card == 0 ? "PRÓLOGO: LA MISIÓN" : "CAPÍTULO 1: EL LABORATORIO SILENCIOSO";
        var header = Ui.Label(Mathf.RoundToInt(39 * scale), TextAnchor.MiddleCenter, FontStyle.Bold);
        header.wordWrap = false;
        var content = new GUIContent(headline);
        float available = panel.width - 28 * scale;
        float measured = header.CalcSize(content).x;
        if (measured > available)
            header.fontSize = Mathf.Max(12, Mathf.FloorToInt(header.fontSize * available / measured));
        GUI.color = new Color(1, .97f, .93f, opacity);
        GUI.Label(new Rect(panel.x, panel.y + 2 * scale, panel.width, 74 * scale), content, header);
        if (hasSubtitle) {
            var small = Ui.Label(Mathf.RoundToInt(18 * scale), TextAnchor.MiddleCenter);
            GUI.Label(new Rect(panel.x, panel.y + 70 * scale, panel.width, 23 * scale), subtitle, small);
        }
        GUI.color = original;
    }
}
}
