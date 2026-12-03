using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace ElDesecho {

public sealed class MainMenu : MonoBehaviour {
    const float ShotSeconds = 5.25f;
    const float StillFade = .35f, VoiceLead = .23f;
    static readonly Color Ink = new(.018f, .021f, .020f);
    static readonly Color Bone = new(.94f, .92f, .84f);
    static readonly Color Rust = new(.65f, .15f, .105f);
    static readonly string[] Cues = {
        "Soy periodista. Un sobre anónimo me trajo reportes de desapariciones.",
        "Seguí las pistas hasta una alcantarilla. Daba a un laboratorio clandestino.",
        "Preparé mi equipo. Esa noche decidí ir solo."
    };
    static readonly string[] Slates = { "01 / EL SOBRE", "02 / LA PISTA", "03 / LA DECISIÓN" };

    Texture2D cover, desk, titleLogo;
    readonly Texture2D[] shots = new Texture2D[3];
    readonly bool[] fallback = new bool[3];
    Texture2D shade;
    AudioSource theme, introMusic, arrivalAudio, introVoice;
    readonly AudioClip[] voices = new AudioClip[3];
    int spokenStill = -1;
    VideoPlayer movie;
    VideoClip clip, arrival;
    bool intro, launched, preparing, videoPlaying, arrivalMode, arrivalAttempted;
    float elapsed, prepareTime;

    void Start() {
        cover = Resources.Load<Texture2D>("Menu/CreatureCover");
        desk = Resources.Load<Texture2D>("Menu/MenuBackground");
        titleLogo = Resources.Load<Texture2D>("Menu/TitleLogo");
        for (int i = 0; i < shots.Length; i++)
            shots[i] = Resources.Load<Texture2D>("Menu/Intro0" + (i + 1));
        if (!shots[0]) { shots[0] = desk; fallback[0] = true; }
        if (!shots[1]) { shots[1] = Resources.Load<Texture2D>("Menu/IntroEvidence"); fallback[1] = true; }
        if (!shots[2]) { shots[2] = Resources.Load<Texture2D>("Menu/IntroStreet"); fallback[2] = true; }
        shade = new Texture2D(128, 1, TextureFormat.RGBA32, false);
        shade.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < shade.width; i++) {
            float t = i / (shade.width - 1f);
            shade.SetPixel(i, 0, new Color(Ink.r, Ink.g, Ink.b, Mathf.Lerp(.98f, .03f, Mathf.SmoothStep(0, 1, t))));
        }
        shade.Apply(false, true);
        if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        var music = Resources.Load<AudioClip>("Menu/MenuTheme");
        if (music) {
            theme = gameObject.AddComponent<AudioSource>();
            theme.clip = music;
            theme.loop = true;
            theme.spatialBlend = 0;
            theme.volume = .36f;
            theme.Play();
        }
        clip = Resources.Load<VideoClip>("Menu/Prologo");
        arrival = Resources.Load<VideoClip>("Menu/Llegada");
        var score = Resources.Load<AudioClip>("Menu/PrologoImagenes");
        if (score) {
            introMusic = gameObject.AddComponent<AudioSource>();
            introMusic.playOnAwake = false;
            introMusic.spatialBlend = 0;
            introMusic.clip = score;
            introMusic.volume = .42f;
        }
        for (int i=0; i<voices.Length; i++) voices[i] = Resources.Load<AudioClip>(IntroVoicePath(i));
        if (System.Array.Exists(voices,v=>v)) {
            introVoice = gameObject.AddComponent<AudioSource>();
            introVoice.playOnAwake = false;
            introVoice.spatialBlend = 0;
            introVoice.volume = .88f;
        }
        arrivalAudio = gameObject.AddComponent<AudioSource>();
        arrivalAudio.playOnAwake = false;
        arrivalAudio.spatialBlend = 0;
        arrivalAudio.volume = .85f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1;
    }

    void BeginIntro() {
        if (intro || launched) return;
        intro = true;
        elapsed = 0;
        if (theme) theme.Stop();
        if (clip) PrepareMovie(clip, false);
        else PlayStillScore();
    }

    void PlayStillScore() {
        if (!introMusic) return;
        introMusic.volume = .42f;
        introMusic.Play();
    }


    static string IntroVoicePath(int index) => "Audio/Voices/Intro/0" + (index + 1);
    static float StillDuration(float voiceSeconds) =>
        voiceSeconds > 0 ? Mathf.Max(ShotSeconds, VoiceLead + .10f + voiceSeconds + StillFade) : ShotSeconds;

    float DurationAt(int index) => StillDuration(voices[index] ? voices[index].length : 0f);
    float TotalStillDuration() {
        float total = 0;
        for (int i=0; i<shots.Length; i++) total += DurationAt(i);
        return total;
    }
    void LocateStill(float timeline, out int index, out float phase) {
        phase = timeline;
        for (index=0; index<shots.Length-1; index++) {
            float duration = DurationAt(index);
            if (phase < duration) break;
            phase -= duration;
        }
    }
    bool TryClaimVoice(int index, float phase) {
        if (spokenStill == index || phase < VoiceLead) return false;
        spokenStill = index;
        return voices[index];
    }
    void UpdateStillAudio() {
        LocateStill(elapsed, out int index, out float phase);
        if (introVoice && TryClaimVoice(index,phase)) {
            introVoice.clip = voices[index];
            introVoice.Play();
        }
        if (introMusic && introMusic.isPlaying) {
            float duck = introVoice && introVoice.isPlaying ? .34f : 1f;
            introMusic.volume = .42f * duck * Mathf.Clamp01((TotalStillDuration()-elapsed)/.75f);
        }
    }
    void StopStillVoice() {
        if (introVoice) {
            introVoice.Stop();
            introVoice.clip = null;
        }
        spokenStill = -1;
    }


    void PrepareMovie(VideoClip source, bool isArrival) {
        StopStillVoice();
        if (introMusic) introMusic.Stop();
        arrivalMode = isArrival;
        if (movie) Destroy(movie);
        movie = gameObject.AddComponent<VideoPlayer>();
        movie.playOnAwake = false;
        movie.isLooping = false;
        movie.renderMode = VideoRenderMode.APIOnly;
        movie.clip = source;
        if (isArrival && source.audioTrackCount > 0) {
            movie.audioOutputMode = VideoAudioOutputMode.AudioSource;
            movie.controlledAudioTrackCount = 1;
            movie.EnableAudioTrack(0, true);
            movie.SetTargetAudioSource(0, arrivalAudio);
        } else movie.audioOutputMode = VideoAudioOutputMode.None;
        movie.prepareCompleted += OnVideoReady;
        movie.loopPointReached += OnVideoDone;
        movie.errorReceived += OnVideoError;
        preparing = true;
        prepareTime = Time.unscaledTime + (isArrival ? 6f : 2.5f);
        movie.Prepare();
    }

    void OnVideoReady(VideoPlayer p) {
        if (p != movie || !intro || !preparing) return;
        preparing = false;
        videoPlaying = true;
        elapsed = 0;
        p.Play();
    }
    void OnVideoDone(VideoPlayer p) { if (p == movie && intro && videoPlaying) FinishIntro(); }
    void OnVideoError(VideoPlayer p, string error) {
        if (p == movie && intro && (preparing || videoPlaying)) MovieFailed();
    }
    void MovieFailed() {
        if (arrivalMode) FinishIntro();
        else UseStills();
    }
    void UseStills() {
        StopStillVoice();
        preparing = videoPlaying = false;
        elapsed = 0;
        if (movie) movie.Stop();
        PlayStillScore();
    }

    void Update() {
        if (!intro) return;

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) { FinishIntro(); return; }
        if (preparing) {
            if (Time.unscaledTime >= prepareTime) MovieFailed();
            return;
        }
        elapsed += Mathf.Min(Time.unscaledDeltaTime, .1f);
        if (videoPlaying) {
            double deadline = movie.clip.length + 2;
            if (elapsed > deadline) FinishIntro();
            else if (movie.time < .05 && elapsed > 3) MovieFailed();
        } else if (elapsed >= TotalStillDuration()) {
            if (arrival && !arrivalAttempted) {
                arrivalAttempted = true;
                PrepareMovie(arrival, true);
            } else FinishIntro();
        } else UpdateStillAudio();
    }

    void FinishIntro() {
        if (launched) return;
        var manager = ChapterManager.Instance;
        if (manager == null || manager.Busy) return;
        StopStillVoice();
        launched = true;
        intro = false;
        if (movie) movie.Stop();
        if (theme) theme.Stop();
        if (introMusic) introMusic.Stop();
        if (arrivalAudio) arrivalAudio.Stop();
        manager.NewGame();
    }

    void OnDisable() => StopStillVoice();
    void OnDestroy() { if (shade) Destroy(shade); }

    static GUIStyle Text(float size, Color color, FontStyle weight = FontStyle.Normal, TextAnchor align = TextAnchor.MiddleLeft) {
        var s = Ui.Label(Mathf.Max(1, Mathf.RoundToInt(size)), align, weight);
        s.normal.textColor = color;
        return s;
    }

    static GUIStyle SubtitleStyle(float scale) {
        var style = Text(26*scale, Bone, FontStyle.Bold, TextAnchor.MiddleCenter);
        style.wordWrap = true;
        return style;
    }

    static bool PlateButton(Rect r, string label, float s, bool primary = false) {
        bool enabled = GUI.enabled;
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        var c = !enabled ? new Color(.08f,.09f,.08f,.60f) :
            primary ? (hover ? new Color(.43f,.13f,.096f,.96f) : new Color(.27f,.072f,.05f,.94f)) :
            (hover ? new Color(.15f,.16f,.14f,.94f) : new Color(.04f,.05f,.042f,.80f));
        Ui.Fill(r, c);
        Ui.Fill(new Rect(r.x, r.y, 3 * s, r.height), primary ? Rust : new Color(.54f,.54f,.46f,enabled ? .52f : .16f));
        var style = Text(22*s, enabled ? Bone : new Color(.48f,.49f,.44f), FontStyle.Bold);
        style.padding = new RectOffset(Mathf.RoundToInt(15*s), 3, 0, 0);
        style.hover.textColor = style.active.textColor = style.focused.textColor = style.normal.textColor;
        return GUI.Button(r, label, style);
    }

    static void DrawArchiveNoise(Rect screen, float s) {
        // Sparse, static interference. Keep text areas clean and avoid flicker.
        float x=screen.width*.47f;
        Ui.Fill(new Rect(x,screen.height*.17f,screen.width*.37f,1.5f*s),new Color(.66f,.15f,.11f,.18f));
        Ui.Fill(new Rect(x+screen.width*.08f,screen.height*.172f,screen.width*.15f,1*s),new Color(.69f,.76f,.68f,.08f));
        Ui.Fill(new Rect(screen.width*.57f,screen.height*.80f,screen.width*.34f,1*s),new Color(.47f,.53f,.49f,.09f));
        Ui.Fill(new Rect(screen.width*.71f,screen.height*.803f,screen.width*.06f,2*s),new Color(.66f,.15f,.11f,.15f));
    }

    static void DrawStamp(Rect r, float s) {
        var border=new Color(.75f,.26f,.18f,.60f);
        Ui.Fill(r,new Color(.11f,.04f,.034f,.78f));
        Ui.Fill(new Rect(r.x,r.y, r.width,1*s),border);
        Ui.Fill(new Rect(r.x,r.yMax-1*s,r.width,1*s),border);
        Ui.Fill(new Rect(r.x,r.y,3*s,r.height),Rust);
        GUI.Label(new Rect(r.x+12*s,r.y,r.width-16*s,r.height),"ARCHIVO 03  /  MATERIAL CONFISCADO",
            Text(14*s,new Color(.93f,.62f,.51f),FontStyle.Bold));
    }

    static bool ArchiveButton(Rect r,string label,float s,bool primary = false) {
        bool enabled=GUI.enabled;
        bool over=enabled&&r.Contains(Event.current.mousePosition);
        var edge=primary ? new Color(.75f,.23f,.14f,enabled?.90f:.35f) : new Color(.51f,.50f,.44f,enabled?.65f:.27f);
        var body=primary ? (over?new Color(.38f,.092f,.066f,.99f):new Color(.28f,.055f,.039f,.97f)) :
            (over?new Color(.17f,.176f,.157f,.97f):new Color(.096f,.104f,.092f,.91f));
        if(!enabled)body=new Color(.085f,.089f,.079f,.62f);
        Ui.Fill(new Rect(r.x+2*s,r.y+3*s,r.width,r.height),new Color(0,0,0,.65f));
        Ui.Fill(r,body);
        for(int i=0;i<7;i++){
            float offset=(3+i*6)*s;
            Ui.Fill(new Rect(r.x+4*s+i*2*s,r.y+offset,r.width-(14+i*4)*s,1*s),
                new Color(.77f,.69f,.54f,enabled?(i%3==0?.053f:.025f):.015f));
        }
        Ui.Fill(new Rect(r.x,r.y,r.width,1.5f*s),edge);
        Ui.Fill(new Rect(r.x,r.yMax-2*s,r.width,2*s),new Color(.019f,.017f,.016f,.9f));
        Ui.Fill(new Rect(r.x,r.y,4*s,r.height),edge);
        Ui.Fill(new Rect(r.xMax-17*s,r.y+6*s,10*s,2*s),edge);
        Ui.Fill(new Rect(r.xMax-8*s,r.y+7*s,2*s,7*s),edge);
        var rivet=new Color(.65f,.52f,.41f,enabled?.55f:.25f);
        Ui.Fill(new Rect(r.xMax-8*s,r.yMax-9*s,3*s,3*s),rivet);

        var style=Text(21*s,enabled?Bone:new Color(.65f,.64f,.57f),FontStyle.Bold);
        style.padding=new RectOffset(Mathf.RoundToInt(19*s),Mathf.RoundToInt(22*s),0,0);
        style.normal.background=style.hover.background=style.active.background=style.focused.background=null;
        style.hover.textColor=style.active.textColor=style.focused.textColor=style.normal.textColor;
        return GUI.Button(r,label,style);
    }


    void OnGUI() {
        var full = new Rect(0, 0, Screen.width, Screen.height);
        var a = Screen.safeArea;
        var safe = new Rect(a.xMin, Screen.height - a.yMax, a.width, a.height);
        if (safe.width < 1 || safe.height < 1) safe = full;
        float s = Mathf.Min(safe.height/720f, safe.width/800f);
        Ui.Fill(full, Ink);
        if (intro) { DrawIntro(full, safe, s); return; }
        if (launched) return;

        var art = cover ? cover : desk;
        // Put the silhouette a little to the right, leaving dark negative space for controls.
        if (art) {
            var artFrame = new Rect(full.width*.15f,0,full.width*.85f,full.height);
            GUI.DrawTexture(artFrame,art,ScaleMode.ScaleAndCrop,true);
        }
        if (shade) GUI.DrawTexture(new Rect(0,0,full.width*.71f,full.height),shade);
        Ui.Fill(full,new Color(0,0,0,.16f));
        DrawArchiveNoise(full,s);
        float x = safe.xMin + 40*s, top = safe.yMin;
        float bw = 342*s;
        DrawStamp(new Rect(x,top+40*s,310*s,29*s),s);
        Ui.Fill(new Rect(x,top+82*s,82*s,3*s),Rust);
        if (titleLogo) {
            float logoHeight = Mathf.Min(112*s, (safe.xMax - x) * titleLogo.height / titleLogo.width);
            float logoWidth = logoHeight * titleLogo.width / titleLogo.height;
            GUI.DrawTexture(new Rect(x, top + 92*s, logoWidth, logoHeight), titleLogo, ScaleMode.ScaleToFit, true);
        } else {
            GUI.Label(new Rect(x,top+92*s,bw,38*s),"E L",Text(28*s,Bone,FontStyle.Bold));
            var title = Text(65*s,Bone,FontStyle.BoldAndItalic);
            title.wordWrap = false;
            GUI.Label(new Rect(x-3*s,top+125*s,445*s,86*s),"DESECHO",title);
        }
        // Angled scratch motifs frame the identity without cutting the button labels.
        Ui.Fill(new Rect(x,top+211*s,234*s,2*s),Rust);
        Ui.Fill(new Rect(x+243*s,top+211*s,28*s,2*s),Rust);
        GUI.Label(new Rect(x,top+225*s,bw,31*s),"ALGO SIGUE AHÍ ABAJO.",Text(16*s,Bone));

        var manager = ChapterManager.Instance;
        float y = top+297*s;
        bool oldEnabled = GUI.enabled;
        GUI.enabled = manager != null && !manager.Busy;
        if (ArchiveButton(new Rect(x,y,bw,59*s),"NUEVA PARTIDA",s,true)) BeginIntro();
        y += 72*s;
        var save = SaveGame.Load();
        var next = ChapterManager.NextChapterTitle();
        int chapter = save?.chapter ?? 0;
        var canContinue = next != null && (Chapters.All[Mathf.Clamp(chapter, 0, Chapters.All.Length - 1)].Built || save?.scene?.Length > 0);
        GUI.enabled = manager != null && !manager.Busy && canContinue;
        if (ArchiveButton(new Rect(x,y,bw,59*s),"CONTINUAR",s)) {
            if (theme) theme.Stop();
            manager.Continue();
        }
        if (canContinue) GUI.Label(new Rect(x,y+62*s,bw,26*s),"PUNTO DE CONTROL  /  "+next,Text(14*s,new Color(.77f,.76f,.66f)));
        y += 100*s;
        GUI.enabled = manager != null && !manager.Busy;
        if (PlayerPrefs.GetInt("eldesecho.completado",0) == 1) {
            if (ArchiveButton(new Rect(x,y,bw,55*s),"VER EPÍLOGO",s)) {
                if (theme) theme.Stop();
                manager.PlayEpilogue();
            }
            y += 67*s;
        }
        GUI.enabled = oldEnabled;
        if (ArchiveButton(new Rect(x,y,bw,55*s),"SALIR",s)) Application.Quit();
    }

    void DrawIntro(Rect full, Rect safe, float s) {
        LocateStill(elapsed, out int index, out float phase);
        float duration = DurationAt(index);
        if (arrivalMode && (preparing || (videoPlaying && (!movie || !movie.texture)))) {
            Ui.Fill(full, Color.black);
        } else if (videoPlaying && movie && movie.texture) {
            GUI.DrawTexture(full,movie.texture,ScaleMode.ScaleToFit,false);
        } else {
            var shot = shots[index];
            if (shot) {
                float z = 1f + .055f * Mathf.Clamp01(phase / duration);
                var frame = new Rect(-full.width*(z-1)/2,-full.height*(z-1)/2,full.width*z,full.height*z);
                if (index == 1 && fallback[index]) GUI.DrawTexture(new Rect(full.width*.27f,full.height*.05f,full.width*.46f,full.height*.86f),shot,ScaleMode.ScaleToFit,false);
                else if (index == 2 && fallback[index])
                    GUI.DrawTextureWithTexCoords(full,shot,new Rect(.08f,.235f,.84f,.683f),false);
                else GUI.DrawTexture(frame,shot,ScaleMode.ScaleAndCrop,true);
            }
            Ui.Fill(new Rect(full.x,full.y,full.width,full.height*.105f),new Color(0,0,0,.88f));
            Ui.Fill(new Rect(full.x,safe.yMax-118*s,full.width,full.height-safe.yMax+118*s),new Color(0,0,0,.88f));
            GUI.Label(new Rect(safe.xMin+32*s,safe.yMin+18*s,safe.width-220*s,38*s),Slates[index],Text(16*s,Bone,FontStyle.Bold));
            GUI.Label(new Rect(safe.xMin+40*s,safe.yMax-102*s,safe.width-80*s,68*s),Cues[index],SubtitleStyle(s));
            for (int i=0;i<shots.Length;i++)
                Ui.Fill(new Rect(safe.center.x+(i-1.5f)*34*s,safe.yMax-21*s,26*s,3*s),i==index?Rust:new Color(.46f,.46f,.42f));
            float fade = Mathf.Max(1 - phase/StillFade, 1 - (duration-phase)/StillFade);
            if (fade>0) Ui.Fill(full,new Color(0,0,0,Mathf.Clamp01(fade)));
        }
        if (PlateButton(new Rect(safe.xMax-170*s,safe.yMin+16*s,153*s,56*s),"SALTAR",s)) FinishIntro();
    }
}
}
