using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ElDesecho {
// Pantalla de juego: objetivo, marcador, GPS, subtitulos y dialogos, indicador de ruido, escondite,
// aviso de interaccion, pausa con historial de frases y controles tactiles.
public sealed class Hud : MonoBehaviour {
    bool paused, mapOpen, settings;
    public static bool MapAvailable(string sceneName) =>
        !string.IsNullOrEmpty(sceneName) && !sceneName.StartsWith("C3_",System.StringComparison.Ordinal) &&
        !sceneName.StartsWith("C2_Ruta_",System.StringComparison.Ordinal);
    bool ShowMapHere => MapAvailable(gameObject.scene.name);
    Volume brightnessVolume;
    VolumeProfile brightnessProfile;
    ColorAdjustments brightnessAdjustment;
    float baselineExposure;
    Vector3? mapGoal;
    Vector3[] mapStreet;
    Vector2Int[] mapRoute;
    static float flashUntil;
    Texture2D instrumentRing, instrumentDisc, routeTriangle;
    Texture2D gpsHalf,goggleLens;
    bool visorRequested;
    float visorChanged=-1;
    float noiseReading;

    static readonly Color Readout = new Color(.86f, .85f, .75f, .95f);
    static readonly Color Track = new Color(.75f, .77f, .67f, .36f);

    public static void Flash() => flashUntil = Time.unscaledTime + .35f;

    void Start() {
        ApplyCursor();
        ApplyBrightness();
        routeTriangle = MakeRouteTriangle();
        if (!TouchControls.Enabled) return;
        instrumentRing = TouchControls.MakeDisc(true);
        instrumentDisc = TouchControls.MakeDisc(false);
    }

    void Update() {
        var player = FirstPersonController.Current;
        if (TouchControls.Enabled && player != null) {
            float reading = Noise.PlayerLevel * (player.Hidden ? .2f : 1f);
            float speed = reading > noiseReading ? 7f : 1.8f;
            noiseReading = Mathf.MoveTowards(noiseReading, reading, speed * Time.deltaTime);
        }
        bool pausePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (player != null && player.Touch != null) pausePressed |= player.Touch.PausePressed;
        if (!ChapterManager.TestMode && player != null && ObjectiveManager.Instance != null &&
            ChapterManager.Instance != null && !ChapterManager.Instance.Busy) {
            var area=TouchControls.SafeGuiRect();
            float scale=TouchControls.ButtonScale(area);
            bool mapKey=ShowMapHere && Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
            if(mapOpen&&!ShowMapHere){mapOpen=false;SetPaused(false);}
            if (mapOpen && (mapKey || pausePressed || SceneMapPanel.Pressed(SceneMapPanel.Close(area,scale),true))) {
                mapOpen=false;
                SetPaused(false);
                return;
            }
            if (mapOpen) return;
            if (ShowMapHere && !paused && !player.InputLocked && !ObjectiveManager.Instance.InDialogue &&
                (mapKey || SceneMapPanel.Pressed(SceneMapPanel.Button(area,scale),false))) {
                mapGoal=SceneMapPanel.FindGoal(ObjectiveManager.Instance.Current,player.transform.position);
                mapStreet=CellGrid.Instance ? null : SceneMapPanel.StreetRoute();
                mapRoute=SceneMapPanel.BuildRoute(CellGrid.Instance,player.transform.position,mapGoal);
                mapOpen=true;
                SetPaused(true);
                return;
            }
        }
        if (ChapterManager.TestMode) pausePressed = false;
        if (pausePressed && ChapterManager.Instance != null && !ChapterManager.Instance.Busy) SetPaused(!paused);
        if (!paused && Cursor.lockState != CursorLockMode.Locked && !TouchControls.Enabled && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ApplyCursor();
    }

    void SetPaused(bool value) {
        paused = value;
        if (!paused) settings = false;
        Time.timeScale = paused ? 0 : 1;
        AudioListener.pause = paused;
        ApplyCursor();
    }

    void ApplyCursor() {
        bool free = paused || TouchControls.Enabled;
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    void OnDestroy() {
        if (brightnessProfile != null) Destroy(brightnessProfile);
        if (instrumentRing != null) Destroy(instrumentRing);
        if (instrumentDisc != null) Destroy(instrumentDisc);
        if (routeTriangle != null) Destroy(routeTriangle);
        if (gpsHalf != null) Destroy(gpsHalf);
        if (goggleLens != null) Destroy(goggleLens);
        Time.timeScale = 1;
        AudioListener.pause = false;
    }

    void OnGUI() {
        var player = FirstPersonController.Current;
        var objectives = ObjectiveManager.Instance;
        float s = Ui.Scale, w = Screen.width, h = Screen.height;
        if (player == null || objectives == null) return;

        bool mobile = TouchControls.Enabled;
        Rect safe = TouchControls.SafeGuiRect();
        float m = TouchControls.ButtonScale(safe);
        var step = objectives.Current;
        if (mapOpen && ShowMapHere) {
            SceneMapPanel.Draw(safe,m,player,step,mapGoal,mapStreet,mapRoute);
            return;
        }
        DrawGoggles(s, w, h);
        if (ShowMapHere && !paused && !objectives.InDialogue && !player.InputLocked)
            SceneMapPanel.DrawButton(SceneMapPanel.Button(safe,m),m);
        if (step != null && !string.IsNullOrEmpty(step.objective)) {
            var style = Ui.Label(Mathf.RoundToInt(20 * s), TextAnchor.UpperCenter);
            string text = step.objective + (step.count > 1 ? $" ({objectives.Progress}/{step.count})" : "");
            float pulse = Time.time - objectives.ObjectiveShownAt < 2.5f ? .6f : .4f;
            if (mobile) {
                var card = new Rect(safe.xMax - 281 * m, safe.yMin + 21 * m, 258 * m, 57 * m);
                var readoutStyle = Ui.Label(Mathf.Max(1, Mathf.RoundToInt(17 * m)), TextAnchor.MiddleRight, FontStyle.Bold);
                readoutStyle.normal.textColor = Readout;
                Ui.Fill(card, new Color(.025f, .029f, .027f, pulse));
                Ui.Fill(new Rect(card.x + 10 * m, card.yMax - 2 * m, card.width - 10 * m, 2 * m), Track);
                Ui.Shadowed(new Rect(card.x + 10 * m, card.y, card.width - 20 * m, card.height), text, readoutStyle);
            } else {
                Ui.Fill(new Rect(w * .2f, 10 * s, w * .6f, 40 * s), new Color(0, 0, 0, pulse));
                Ui.Shadowed(new Rect(w * .2f, 18 * s, w * .6f, 40 * s), text, style);
            }
        }

        if (!objectives.InDialogue) {
            if(ShowMapHere) DrawMarker(player, step, s);
            if(mobile) DrawInstrumentStatus(player,safe,m);
            DrawStatus(player, s, h, !mobile);
        }
        DrawSubtitle(objectives, s, w, h);

        var photoTool = player.EvidenceCamera;
        if (!paused && !objectives.InDialogue && photoTool && photoTool.Ready)
            photoTool.DrawHud(s, w, h);
        if (player.Focus != null && !objectives.InDialogue && !(player.Focus.photo && photoTool && photoTool.Ready)) {
            var style = Ui.Label(Mathf.RoundToInt(20 * s), TextAnchor.MiddleCenter, FontStyle.Bold);
            string key = TouchControls.Enabled ? "USAR" : "E";
            Ui.Shadowed(new Rect(w * .3f, h * .56f, w * .4f, 40 * s), key + " · " + player.Focus.prompt, style);
        }
        GUI.Label(new Rect(w / 2 - 8, h / 2 - 12, 20, 24), "·", Ui.Label(Mathf.RoundToInt(24 * s)));

        if (player.Touch != null) player.Touch.Draw();
        if (!TouchControls.Enabled && step != null && Time.time - objectives.ObjectiveShownAt < 8 && objectives.Index == 0 && !objectives.InDialogue)
            Ui.Shadowed(new Rect(16 * s, h - 40 * s, w, 30 * s), "WASD caminar · Raton mirar · Shift correr · C agacharse · F linterna · E usar o continuar · Esc pausa", Ui.Label(Mathf.RoundToInt(15 * s)));

        if (Time.unscaledTime < flashUntil) Ui.Fill(new Rect(0, 0, w, h), new Color(1, 1, 1, (flashUntil - Time.unscaledTime) / .35f));
        if (paused) DrawPause(objectives, s, w, h);
    }

    static void DrawSubtitle(ObjectiveManager objectives, float s, float w, float h) {
        var line = objectives.Subtitle;
        if (string.IsNullOrEmpty(line)) return;
        DrawReadableSubtitle(line, objectives.InDialogue, true, s);
    }

    internal static void DrawReadableSubtitle(string line, bool dialogue, bool hints, float s) {
        Rect safe = TouchControls.SafeGuiRect();
        float width = safe.width * (TouchControls.Enabled ? .52f : .76f);
        var style = Ui.Label(Mathf.RoundToInt(23 * s * GameAccess.Subtitles), TextAnchor.MiddleCenter);
        style.wordWrap = true;
        var text = new GUIContent(line);
        float padding = 12*s;
        float textHeight = Mathf.Max(34*s, style.CalcHeight(text, width-2*padding));
        bool hasHint = hints && (dialogue || !TouchControls.Enabled);
        float height = textHeight + 2*padding + (hasHint ? 22*s : 0);
        var box = new Rect(safe.center.x-width*.5f, safe.yMax - 58*s - height, width, height);
        Ui.Fill(box, new Color(0, 0, 0, dialogue ? .88f : .79f));
        GUI.Label(new Rect(box.x+padding, box.y+padding, width-2*padding, textHeight), text, style);
        if (!hasHint) return;
        var hint = dialogue ? (TouchControls.Enabled ? "Toca USAR para continuar" : "E · Continuar") : "E · Saltar";
        var small = Ui.Label(Mathf.RoundToInt(15 * s), TextAnchor.MiddleRight, FontStyle.Bold);
        small.normal.textColor = dialogue ? new Color(1, .85f, .4f) : new Color(1, 1, 1, .65f);
        GUI.Label(new Rect(box.x+padding, box.yMax-29*s, width-2*padding, 22*s), hint, small);
    }

    // Indicador de ruido (sutil) y estado: escondido, atrapado, adrenalina, sin linterna.
    static void DrawStatus(FirstPersonController player, float s, float h, bool legacyNoise) {
        if (legacyNoise) {
        float level = player.Hidden ? Noise.PlayerLevel * .2f : Noise.PlayerLevel;
        var bar = new Rect(20 * s, h - 92 * s, 150 * s, 8 * s);
        Ui.Fill(bar, new Color(1, 1, 1, .12f));
        var color = Color.Lerp(new Color(.6f, .9f, .7f, .7f), new Color(1, .2f, .15f, .9f), level);
        Ui.Fill(new Rect(bar.x, bar.y, bar.width * level, bar.height), color);
        var small = Ui.Label(Mathf.RoundToInt(14 * s));
        small.normal.textColor = new Color(1, 1, 1, .6f);
        GUI.Label(new Rect(bar.x, bar.y - 20 * s, 200 * s, 20 * s), "RUIDO", small);
        }
        string status = player.Trapped ? "¡ATRAPADO EN UNA TRAMPA!" : player.Hidden ? "ESCONDIDO" : player.BoostLeft > 0 ? "ADRENALINA " + Mathf.CeilToInt(player.BoostLeft) + " s" : null;
        if (status != null) Ui.Shadowed(new Rect(20 * s, h - 126 * s, 400 * s, 30 * s), status, Ui.Label(Mathf.RoundToInt(18 * s), TextAnchor.UpperLeft, FontStyle.Bold));
        else if (Equipment.Flashlight && !TouchControls.Enabled)
            Ui.Shadowed(new Rect(20 * s, h - 126 * s, 400 * s, 30 * s),
                "Linterna: " + Percent(Equipment.FlashlightCharge), Ui.Label(Mathf.RoundToInt(15 * s)));
        else if (!Equipment.Flashlight) Ui.Shadowed(new Rect(20 * s, h - 126 * s, 400 * s, 30 * s), "Sin linterna", Ui.Label(Mathf.RoundToInt(15 * s)));
        DrawTools(player, s, h, legacyNoise);
    }

    // Gafas, antidoto y adrenalina: solo lo que el jugador ya tiene.
    static void DrawTools(FirstPersonController player, float s, float h, bool legacyNoise) {
        var tools = player.Tools;
        if (tools == null) return;
        var style = Ui.Label(Mathf.RoundToInt(15 * s));
        float y = h - 70 * s;
        string keys = TouchControls.Enabled ? "" : "G ";
        if (legacyNoise && Equipment.Goggles) {
            var bar = new Rect(200 * s, y, 120 * s, 8 * s);
            Ui.Fill(bar, new Color(1, 1, 1, .12f));
            Ui.Fill(new Rect(bar.x, bar.y, bar.width * tools.Battery / tools.batterySeconds, bar.height), tools.Recharging ? new Color(1, .4f, .2f, .8f) : new Color(.4f, 1, .5f, .8f));
            GUI.Label(new Rect(bar.x, bar.y - 20 * s, 220 * s, 20 * s), keys + (tools.Recharging ? "GAFAS " + Mathf.CeilToInt(tools.GogglesReadyIn) + " s" : "VISION NOCTURNA"), style);
        }
        if (Equipment.Antidote) GUI.Label(new Rect(340 * s, y - 20 * s, 220 * s, 22 * s), (TouchControls.Enabled ? "" : "Q ") + (tools.AntidoteEffectIn > 0 ? "ANTIDOTO activo" : tools.AntidoteReadyIn > 0 ? "ANTIDOTO " + Mathf.CeilToInt(tools.AntidoteReadyIn) + " s" : "ANTIDOTO listo"), style);
        if (Equipment.Adrenaline) GUI.Label(new Rect(500 * s, y - 20 * s, 220 * s, 22 * s), (TouchControls.Enabled ? "" : "R ") + (player.BoostLeft > 0 ? "ADRENALINA activa" : tools.AdrenalineCooldownIn > 0 ? "ADRENALINA " + Mathf.CeilToInt(tools.AdrenalineCooldownIn) + " s" : "ADRENALINA lista"), style);
        if (Equipment.Stones > 0) GUI.Label(new Rect(660 * s, y - 20 * s, 240 * s, 22 * s), (TouchControls.Enabled ? "" : "T ") + "PIEDRAS x" + Equipment.Stones, style);
    }

    // Vision de las gafas: tinte verde y, a traves de las paredes, criaturas (rojo), objetos (amarillo) y pasillos bloqueados (naranja).
    void DrawGoggles(float s,float w,float h) {
        if(Event.current.type!=EventType.Repaint) return;
        var tools=PlayerTools.Current;
        var cam=Camera.main;
        if(!cam || tools==null) return;
        if(tools.GogglesOn!=visorRequested) {
            visorRequested=tools.GogglesOn;
            visorChanged=Time.unscaledTime;
        }
        float fill=Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.unscaledTime-visorChanged)*4.5f));
        float show=visorRequested?fill:1-fill;
        if(!visorRequested && visorChanged<0 || show<=.002f) return;
        if(!goggleLens) goggleLens=MakeGoggleLens();
        var color=GUI.color;
        Ui.Fill(new Rect(0,0,w,h),new Color(.08f,.42f,.22f,.15f*show));
        GUI.color=new Color(.025f,.047f,.034f,.88f*show);
        GUI.DrawTexture(new Rect(0,0,w,h),goggleLens);
        GUI.color=color;
        var safe=TouchControls.SafeGuiRect();
        var s0=new Color(.59f,1f,.67f,.62f*show);
        var label=Ui.Label(Mathf.Max(11,Mathf.RoundToInt(14*s)),TextAnchor.MiddleCenter,FontStyle.Bold);
        label.normal.textColor=s0;
        var center=new Vector2(safe.center.x,safe.center.y);
        var glance=new Vector2(Mathf.Min(w*.16f,safe.width*.25f),safe.height*.16f);
        for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2) {
            var pin=center+new Vector2(glance.x*x,glance.y*y);
            Ui.Fill(new Rect(pin.x-(x>0?18*s:0),pin.y,18*s,1.5f*s),s0);
            Ui.Fill(new Rect(pin.x,pin.y-(y>0?13*s:0),1.5f*s,13*s),s0);
        }
        Ui.Shadowed(new Rect(center.x-115*s,center.y-glance.y-30*s,230*s,22*s),
            "VISIÓN NOCTURNA  "+Mathf.CeilToInt(tools.Battery)+" s",label);
        if(!visorRequested) return;
        foreach(var t in Object.FindObjectsByType<XRayTarget>()) {
            if(!t.isActiveAndEnabled) continue;
            var p=cam.WorldToScreenPoint(t.Position);
            bool creature=t.kind==XRayKind.Creature,item=t.kind==XRayKind.Item;
            if(p.z<=0 || p.z>45 || !creature && (t.Position-cam.transform.position).sqrMagnitude>18f*18f) continue;
            var col=creature?new Color(1,.26f,.22f):item?new Color(.95f,1f,.45f):new Color(1,.61f,.25f);
            string mark=creature?"!":item?"+":"×";
            var icon=Ui.Label(Mathf.RoundToInt((creature?31:24)*s),TextAnchor.MiddleCenter,FontStyle.Bold);
            icon.normal.textColor=col;
            var rect=new Rect(p.x-72*s,h-p.y-34*s,144*s,68*s);
            Ui.Shadowed(rect,mark+"\n"+(string.IsNullOrEmpty(t.label)?"":t.label+" ")+Mathf.RoundToInt(p.z)+" m",icon);
        }
    }
    static Texture2D MakeGoggleLens() {
        const int n=192;
        var tex=new Texture2D(n,n/2,TextureFormat.RGBA32,false){name="Marco óptico visión nocturna",wrapMode=TextureWrapMode.Clamp};
        var p=new Color32[n*n/2];
        for(int y=0;y<n/2;y++)for(int x=0;x<n;x++) {
            float u=(x+.5f)/n*2-1,v=(y+.5f)/(n/2)*2-1;
            float r=Mathf.Sqrt(u*u*.83f+v*v*1.06f);
            float edge=Mathf.SmoothStep(0,.94f,Mathf.InverseLerp(.70f,1.17f,r));
            float noise=((x*17+y*101+x*y*31)%37)/37f;
            p[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(Mathf.Min(1,edge+.027f*noise)*255));
        }
        tex.SetPixels32(p);tex.Apply(false,true);return tex;
    }

    static void DrawMarker(FirstPersonController player, ObjectiveStep step, float s) {
        if (step == null || step.marker == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        var p = cam.WorldToScreenPoint(step.marker.position);
        if (p.z <= 0) return;
        float distance = Vector3.Distance(player.transform.position, step.marker.position);
        var style = Ui.Label(Mathf.RoundToInt(16 * s), TextAnchor.MiddleCenter, FontStyle.Bold);
        var r = new Rect(p.x - 40 * s, Screen.height - p.y - 34 * s, 80 * s, 40 * s);
        Ui.Shadowed(r, "◆\n" + Mathf.RoundToInt(distance) + " m", style);
    }

    // During the prologue, both PC and Android use the same compact half-dial.
    void DrawPrologueGps(FirstPersonController player,ObjectiveManager objectives,Rect safe,float s) {
        if (!gpsHalf) gpsHalf=MakeGpsHalf();
        var origin=new Vector2(safe.center.x,safe.yMin+100*s);
        float radius=56*s;
        var tint=GUI.color;
        GUI.color=new Color(.018f,.051f,.041f,.92f);
        GUI.DrawTexture(new Rect(origin.x-radius,origin.y-radius,radius*2,radius),gpsHalf);
        GUI.color=tint;
        var grid=new Color(.59f,.82f,.63f,.36f);
        TouchControls.InstrumentLine(origin-Vector2.right*radius,origin+Vector2.right*radius,s,grid);
        for(int i=0;i<=12;i++) {
            float a=i*Mathf.PI/12f;
            var v=new Vector2(-Mathf.Cos(a),-Mathf.Sin(a));
            float tick=i%3==0?8*s:4*s;
            TouchControls.InstrumentLine(origin+v*(radius-tick),origin+v*radius,s,grid);
        }
        bool guides=objectives.TryGetGpsGuide(player.transform.position,out var target,out var meters);
        string status=!guides?"GPS SIN RUTA":objectives.GpsDestination+" · "+Mathf.RoundToInt(meters)+" m";
        if(guides) {
            var flat=target-player.transform.position;flat.y=0;
            float raw=Vector3.SignedAngle(player.transform.forward,flat,Vector3.up);
            float heading=Mathf.Clamp(raw,-87f,87f);
            if(Mathf.Abs(raw)>90) status=(raw<0?"Gira a la izquierda":"Gira a la derecha")+" · "+Mathf.RoundToInt(meters)+" m";
            float rad=heading*Mathf.Deg2Rad;
            var pin=origin+new Vector2(Mathf.Sin(rad),-Mathf.Cos(rad))*(radius*.58f);
            DrawRouteTriangle(pin,heading,18*s,new Color(.53f,1f,.31f));
        }
        var style=Ui.Label(Mathf.Max(1,Mathf.RoundToInt(13*s)),TextAnchor.MiddleCenter,FontStyle.Bold);
        style.normal.textColor=Readout;
        Ui.Shadowed(new Rect(origin.x-142*s,origin.y+2*s,284*s,21*s),status,style);
    }

    static Texture2D MakeGpsHalf() {
        const int size=96;
        var tex=new Texture2D(size,size/2,TextureFormat.RGBA32,false){name="Medio radar de prólogo",wrapMode=TextureWrapMode.Clamp};
        var p=new Color32[size*size/2];
        for(int y=0;y<size/2;y++)for(int x=0;x<size;x++) {
            float distance=new Vector2(x+.5f-size/2f,y+.5f).magnitude;
            p[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(Mathf.Clamp01(size/2f-distance)*255));
        }
        tex.SetPixels32(p);tex.Apply(false,true);return tex;
    }

    void DrawRadar(FirstPersonController player, ObjectiveManager objectives, Rect safe, float s) {
        if (!Equipment.Gps || instrumentRing == null) return;
        var at = new Vector2(safe.center.x, safe.yMin + 82 * s);
        float radius = 61 * s;
        bool hasRoute = objectives.TryGetGpsGuide(player.transform.position, out var target, out var meters);
        float charge = Equipment.GpsCharge;
        bool powered = charge > 0;
        var nightGreen = new Color(.37f, 1f, .19f, 1f);

        InstrumentDisc(instrumentDisc, at, radius, new Color(.018f, .045f, .038f, .73f));
        InstrumentDisc(instrumentRing, at, radius, powered ? Readout : Track);
        InstrumentDisc(instrumentRing, at, radius * .68f, Track);
        var grid = new Color(.74f, .79f, .70f, .24f);
        TouchControls.InstrumentLine(at - new Vector2(radius, 0), at + new Vector2(radius, 0), s, grid);
        TouchControls.InstrumentLine(at - new Vector2(0, radius), at + new Vector2(0, radius), s, grid);
        if (hasRoute && powered) {
            var toward = target - player.transform.position;
            float heading = Vector3.SignedAngle(player.transform.forward, new Vector3(toward.x, 0, toward.z), Vector3.up);
            nightGreen.a = Mathf.Lerp(.68f, 1f, objectives.Current.gpsSignal);
            DrawRouteTriangle(at, heading, 27 * s, nightGreen);
        }
        string label = !powered ? "GPS / SIN CARGA" : !hasRoute ? "GPS / SIN RUTA" :
            objectives.GpsDestination + " / " + Mathf.RoundToInt(meters) + " m";
        var style = Ui.Label(Mathf.Max(1, Mathf.RoundToInt(14 * s)), TextAnchor.MiddleCenter, FontStyle.Bold);
        style.normal.textColor = Readout;
        Ui.Shadowed(new Rect(at.x - 120 * s, at.y + radius + 3 * s, 240 * s, 21 * s), label, style);
        DrawPowerIcon(new Vector2(at.x - 29 * s, at.y + radius + 24 * s), s, ChargeCells(charge), ChargeColor(charge));
        GUI.Label(new Rect(at.x + 7 * s, at.y + radius + 21 * s, 55 * s, 20 * s), Percent(charge),
            Ui.Label(Mathf.Max(1, Mathf.RoundToInt(11 * s)), TextAnchor.MiddleLeft, FontStyle.Bold));
    }

    static string Percent(float charge) => Mathf.CeilToInt(charge * 100f) + "%";
    static int ChargeCells(float charge) => Mathf.CeilToInt(charge * 3f);
    static Color ChargeColor(float charge) => charge <= 0 ? Track : charge < .20f ? new Color(1, .63f, .29f) : Readout;

    static Texture2D MakeRouteTriangle() {
        const int size = 48;
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) {
                float side = (size - 5 - y) * .54f - Mathf.Abs(x + .5f - size * .5f);
                float alpha = Mathf.Clamp01(Mathf.Min(side, y - 4f) + .5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
            }
        t.SetPixels32(pixels);
        t.Apply(false, true);
        return t;
    }

    void DrawRouteTriangle(Vector2 center, float heading, float size, Color ink) {
        if (!routeTriangle) return;
        var matrix = GUI.matrix;
        var tint = GUI.color;
        GUIUtility.RotateAroundPivot(heading, center);
        GUI.color = ink;
        GUI.DrawTexture(new Rect(center.x - size / 2, center.y - size * .39f, size, size), routeTriangle);
        GUI.matrix = matrix;
        GUI.color = tint;
    }

    static void InstrumentDisc(Texture2D texture, Vector2 center, float radius, Color tint) {
        var saved = GUI.color;
        GUI.color = tint;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), texture);
        GUI.color = saved;
    }

    void DrawInstrumentStatus(FirstPersonController player, Rect safe, float s) {
        float x = safe.xMin + 116 * s, y = safe.yMin + 22 * s;
        var panel = new Rect(x, y, 183 * s, 46 * s);
        Ui.Fill(panel, new Color(.018f, .022f, .021f, .68f));
        var font = Ui.Label(Mathf.Max(1, Mathf.RoundToInt(12 * s)), TextAnchor.MiddleLeft, FontStyle.Bold);
        font.normal.textColor = Readout;
        GUI.Label(new Rect(x + 10 * s, y + 2 * s, panel.width, 18 * s), "RUIDO", font);

        var baseAt = new Vector2(x + 10 * s, y + 32 * s);
        var ink = Color.Lerp(new Color(.70f,.82f,.73f,.86f), new Color(1,.37f,.23f,1), noiseReading);
        float t = Time.time;
        var prev = baseAt;
        for (int i = 1; i <= 16; i++) {
            float phase = (i - t * (7 + 7 * noiseReading)) * .53f;
            float edge = Mathf.Min(1f, Mathf.Min(i, 16 - i) * .4f);
            float amplitude = (.3f + 8.7f * noiseReading) * edge;
            var next = baseAt + new Vector2(i * 4.25f, (Mathf.Sin(phase * 1.7f) * .35f + Mathf.Sin(phase * 3.1f) * .55f) * amplitude) * s;
            TouchControls.InstrumentLine(prev, next, Mathf.Max(1, 1.6f * s), ink);
            prev = next;
        }
        for (int i = 0; i < 7; i++) {
            bool lit = noiseReading > i / 7f + .02f;
            Ui.Fill(new Rect(x + (94 + i * 11) * s, y + 27 * s, 7 * s, 10 * s), lit ? ink : Track);
        }

        bool litUp = Equipment.Flashlight && player.flashlight != null && player.flashlight.enabled;
        float charge = Equipment.Flashlight ? Equipment.FlashlightCharge : 0;
        string power = !Equipment.Flashlight ? "SIN LINTERNA" : charge <= 0 ? "LUZ SIN CARGA" :
            (litUp ? "LUZ " : "LUZ OFF ") + Percent(charge);
        DrawPowerIcon(new Vector2(x + 10 * s, y + 54 * s), s, ChargeCells(charge), ChargeColor(charge));
        GUI.Label(new Rect(x + 47 * s, y + 51 * s, 125 * s, 19 * s), power, font);
        var tools = player.Tools;
        if (Equipment.Goggles && tools != null) {
            int cells = Mathf.CeilToInt(Mathf.Clamp01(tools.Battery / Mathf.Max(.01f, tools.batterySeconds)) * 3);
            DrawPowerIcon(new Vector2(x + 10 * s, y + 79 * s), s, cells, tools.Recharging ? new Color(1, .5f, .27f) : Readout);
            GUI.Label(new Rect(x + 47 * s, y + 76 * s, 140 * s, 19 * s), tools.Recharging ? "GAFAS RECARGA" : "GAFAS", font);
        }
    }

    static void DrawPowerIcon(Vector2 at, float s, int cells, Color tint) {
        Ui.Fill(new Rect(at.x, at.y, 30 * s, 13 * s), tint);
        Ui.Fill(new Rect(at.x + 2 * s, at.y + 2 * s, 26 * s, 9 * s), new Color(.024f,.03f,.027f,.98f));
        Ui.Fill(new Rect(at.x + 30 * s, at.y + 4 * s, 3 * s, 5 * s), tint);
        for (int i = 0; i < 3; i++)
            if (i < cells) Ui.Fill(new Rect(at.x + (4 + i * 8) * s, at.y + 3 * s, 6 * s, 7 * s), tint);
    }


    void DrawGps(FirstPersonController player, ObjectiveManager objectives, float s, float w) {
        if (!Equipment.Gps) return;
        bool hasRoute = objectives.TryGetGpsGuide(player.transform.position, out var target, out var meters);
        float charge = Equipment.GpsCharge;
        var box = new Rect(w - 220 * s, 64 * s, 200 * s, 82 * s);
        Ui.Fill(box, new Color(.02f, .08f, .05f, .75f));
        var text = Ui.Label(Mathf.RoundToInt(15 * s), TextAnchor.UpperLeft, FontStyle.Bold);
        text.normal.textColor = ChargeColor(charge);
        GUI.Label(new Rect(box.x + 10 * s, box.y + 6 * s, 185 * s, 24 * s), "GPS  " + Percent(charge), text);
        string status = charge <= 0 ? "SIN CARGA" : !hasRoute ? "SIN RUTA" :
            objectives.GpsDestination + "  " + Mathf.RoundToInt(meters) + " m";
        GUI.Label(new Rect(box.x + 54 * s, box.y + 40 * s, 145 * s, 35 * s), status, text);
        if (!hasRoute || charge <= 0) return;
        var to = target - player.transform.position;
        float angle = Vector3.SignedAngle(player.transform.forward, new Vector3(to.x, 0, to.z), Vector3.up);
        DrawRouteTriangle(new Vector2(box.x + 29 * s, box.y + 51 * s), angle, 27 * s, new Color(.37f, 1f, .19f));
    }

    void ApplyBrightness() {
        if (GameAccess.Brightness <= 0f) {
            if (brightnessVolume) brightnessVolume.weight = 0f;
            return;
        }
        if (!brightnessVolume) {
            var existing = VolumeManager.instance.stack?.GetComponent<ColorAdjustments>();
            baselineExposure = existing != null ? existing.postExposure.value : 0f;
            brightnessVolume = gameObject.AddComponent<Volume>();
            brightnessVolume.isGlobal = true;
            brightnessVolume.priority = 1000;
            brightnessProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            brightnessAdjustment = brightnessProfile.Add<ColorAdjustments>(false);
            brightnessVolume.sharedProfile = brightnessProfile;
        }
        brightnessAdjustment.postExposure.Override(baselineExposure + GameAccess.Brightness);
        brightnessVolume.weight = 1f;
    }

    void DrawSettings(float x, float y, float width, float s) {
        SettingRow("Sensibilidad", GameAccess.Sensitivity, .1f, GameAccess.SetSensitivity, x, y, width, s);
        SettingRow("Botones", GameAccess.Buttons, .04f, GameAccess.SetButtons, x, y + 54*s, width, s);
        SettingRow("Brillo", GameAccess.Brightness, .3f, GameAccess.SetBrightness, x, y + 108*s, width, s);
        SettingRow("Subtitulos", GameAccess.Subtitles, .15f, GameAccess.SetSubtitles, x, y + 162*s, width, s);
    }

    void SettingRow(string label, float value, float delta, System.Action<float> setter,
                    float x, float y, float width, float s) {
        const float height = 46;
        var style = Ui.Label(Mathf.RoundToInt(17*s), TextAnchor.MiddleLeft);
        var button = Ui.Button(Mathf.RoundToInt(20*s));
        string amount = label == "Brillo" ? $"+{value:0.0}" : $"{Mathf.RoundToInt(value*100)}%";
        GUI.Label(new Rect(x, y, width-100*s, height*s), label + "  " + amount, style);
        if (GUI.Button(new Rect(x+width-96*s,y,44*s,height*s), "−", button)) { setter(value-delta); ApplyBrightness(); }
        if (GUI.Button(new Rect(x+width-44*s,y,44*s,height*s), "+", button)) { setter(value+delta); ApplyBrightness(); }
    }

    void DrawPause(ObjectiveManager objectives, float s, float w, float h) {
        Ui.Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, .8f));
        GUI.Label(new Rect(0, h * .08f, w, 60 * s), "PAUSA", Ui.Label(Mathf.RoundToInt(40 * s), TextAnchor.MiddleCenter, FontStyle.Bold));
        float bw = Mathf.Min(360 * s, w * .4f), x = w * .08f;
        var button = Ui.Button(Mathf.RoundToInt(20 * s));
        if (GUI.Button(new Rect(x, h * .3f, bw, 52 * s), "CONTINUAR", button)) SetPaused(false);
        if (GUI.Button(new Rect(x, h * .3f + 64 * s, bw, 52 * s), "MENU PRINCIPAL", button)) {
            SetPaused(false);
            ChapterManager.Instance.ToMenu();
        }
        if (GUI.Button(new Rect(x, h * .3f + 128 * s, bw, 52 * s), settings ? "OCULTAR AJUSTES" : "AJUSTES", button))
            settings = !settings;
        float hx = x + bw + 40 * s, hw = w - hx - w * .06f;
        if (settings) {
            DrawSettings(hx, h * .23f, hw, s);
            return;
        }
        GUI.Label(new Rect(hx, h * .22f, hw, 30 * s), "Ultimas frases", Ui.Label(Mathf.RoundToInt(18 * s), TextAnchor.UpperLeft, FontStyle.Bold));
        var lineStyle = Ui.Label(Mathf.RoundToInt(15 * s));
        float y = h * .22f + 34 * s;
        var history = objectives.History;
        for (int i = Mathf.Max(0, history.Count - 8); i < history.Count; i++) {
            float lh = lineStyle.CalcHeight(new GUIContent(history[i]), hw);
            GUI.Label(new Rect(hx, y, hw, lh), "· " + history[i], lineStyle);
            y += lh + 6 * s;
        }
    }
}
}
