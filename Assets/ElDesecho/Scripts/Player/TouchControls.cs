using System;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace ElDesecho {
// Controles tactiles: joystick a la izquierda, mirar arrastrando a la derecha y botones de accion.
// Se activan solos en telefono; en PC se pueden ver con el argumento -tactil.
[DefaultExecutionOrder(-80)]
public sealed class TouchControls : MonoBehaviour {
    public static bool Enabled => Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-tactil") >= 0;

    public Vector2 Move { get; private set; }
    public Vector2 Look { get; private set; }
    public bool InteractPressed { get; private set; }
    public bool LightPressed { get; private set; }
    public bool CrouchHeld { get; private set; }
    public bool RunHeld { get; private set; }
    public bool PausePressed { get; private set; }
    public bool JumpPressed { get; private set; }
    public bool GogglesPressed { get; private set; }
    public bool AntidotePressed { get; private set; }
    public bool DosePressed { get; private set; }
    public bool StonePressed { get; private set; } public bool GpsPressed { get; private set; }

    const float StickRadius = 70;
    int moveId = -1, lookId = -1;
    Vector2 moveOrigin, movePoint;

    FirstPersonController player;
    Texture2D joystickBase, joystickKnob, flashlightOn, flashlightOff, stone, hand;
    Texture2D run, jump, crouch, circle, rim;
    bool enhancedTouchEnabled;

    void OnEnable() {
        if (!Enabled) return;
        EnhancedTouchSupport.Enable();
        enhancedTouchEnabled = true;
    }

    void OnDisable() {
        if (enhancedTouchEnabled) EnhancedTouchSupport.Disable();
        enhancedTouchEnabled = false;
        moveId = lookId = -1;
        Move = Look = Vector2.zero;
    }

    void OnDestroy() {
        if (circle != null) Destroy(circle);
        if (rim != null) Destroy(rim);
    }

    internal static Texture2D MakeDisc(bool outline) {
        const int side = 96;
        var tex = new Texture2D(side, side, TextureFormat.RGBA32, false) {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[side * side];
        for (int y = 0; y < side; ++y) {
            for (int x = 0; x < side; ++x) {
                float d = new Vector2(x + .5f - side * .5f, y + .5f - side * .5f).magnitude;
                float a = Mathf.Clamp01(side * .5f - d);
                if (outline) a *= Mathf.Clamp01(d - (side * .5f - 3f));
                pixels[y * side + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * a));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    void Awake() {
        if (!Enabled) return;
        player = GetComponent<FirstPersonController>();
        circle = MakeDisc(false);
        rim = MakeDisc(true);
        joystickBase = LoadHudIcon("hud_joystick_base");
        joystickKnob = LoadHudIcon("hud_joystick_knob");
        flashlightOn = LoadHudIcon("hud_btn_flashlight_on");
        flashlightOff = LoadHudIcon("hud_btn_flashlight_off");
        stone = LoadHudIcon("hud_btn_stone");
        hand = LoadHudIcon("hud_icon_hand");
        run = LoadHudIcon("hud_btn_run");
        jump = LoadHudIcon("hud_btn_jump");
        crouch = LoadHudIcon("hud_btn_crouch");
    }

    static Texture2D LoadHudIcon(string name) => Resources.Load<Texture2D>("TouchHud/" + name);

    enum Action { Interact, Light, Crouch, Run, Pause, Jump, Goggles, Antidote, Dose, Stone, Gps }
    static readonly Action[] Actions = { Action.Interact, Action.Light, Action.Crouch, Action.Run, Action.Pause, Action.Jump, Action.Goggles, Action.Antidote, Action.Dose, Action.Stone, Action.Gps };

    // Los botones de herramientas solo aparecen cuando el jugador ya las tiene.
    static bool Visible(Action a) => a switch {
        Action.Goggles => Equipment.Goggles,
        Action.Antidote => Equipment.Antidote,
        Action.Dose => Equipment.Adrenaline,
        Action.Stone => Equipment.Stones > 0, Action.Gps => Equipment.Gps,
        _ => true,
    };

    internal static Rect SafeGuiRect() {
        var safe = Screen.safeArea;
        if (safe.width <= 0 || safe.height <= 0) return new Rect(0, 0, Screen.width, Screen.height);
        return new Rect(safe.xMin, Screen.height - safe.yMax, safe.width, safe.height);
    }

    // Mantiene el centro libre para mirar. El HUD y los toques comparten la misma geometria.
    internal static float ButtonScale(Rect safe) => Mathf.Min(safe.width / 780f, safe.height / 720f);

    static Rect ButtonRect(Action action, Rect safe, float scale) {
        if (action == Action.Pause) return Centered(new Vector2(safe.xMin + 64 * scale, safe.yMin + 66 * scale), 80 * scale * GameAccess.Buttons);
        (float x, float y, float diameter) = action switch {
            Action.Crouch => (78, 74, 100),
            Action.Jump => (216, 74, 100),
            Action.Run => (147, 191, 100),
            Action.Interact => (268, 231, 102),
            Action.Light => (88, 326, 136),
            Action.Stone => (246, 351, 99),
            Action.Gps => (75, 584, 88), Action.Goggles => (78, 468, 96),
            Action.Antidote => (204, 468, 96),
            _ => (330, 468, 96),
        };
        return Centered(new Vector2(safe.xMax - x * scale, safe.yMax - y * scale), diameter * scale * GameAccess.Buttons);
    }

    static Rect Centered(Vector2 center, float size) =>
        new Rect(center.x - size * .5f, center.y - size * .5f, size, size);



    internal static void InstrumentLine(Vector2 a, Vector2 b, float width, Color color) {
        var delta = b - a;
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
        Ui.Fill(new Rect(a.x, a.y - width * .5f, delta.magnitude, width), color);
        GUI.matrix = matrix;
    }

    string Label(Action action) => action switch {
        Action.Interact => "USAR",
        Action.Light => !Equipment.Flashlight ? "Sin linterna" : Equipment.FlashlightCharge <= 0 ? "Sin carga" : "LUZ",
        Action.Crouch => player != null && player.Crouched ? "LEVANTAR" : "AGACHAR",
        Action.Run => "CORRER",
        Action.Jump => "SALTAR",
        Action.Gps => "GPS", Action.Goggles => "GAFAS",
        Action.Antidote => "ANTIDOTO",
        Action.Dose => "ADRENALINA",
        Action.Stone => "PIEDRA x" + Equipment.Stones,
        _ => "PAUSA",
    };

    void Update() {
        InteractPressed = LightPressed = PausePressed = JumpPressed = GogglesPressed = AntidotePressed = DosePressed = StonePressed = GpsPressed = false;
        Look = Vector2.zero;
        if (!enhancedTouchEnabled || Time.timeScale == 0f) {
            moveId = lookId = -1;
            Move = Vector2.zero;
            return;
        }
        bool moveSeen = false, lookSeen = false;
        // EnhancedTouch conserva Began aunque se reciba Began y Ended en la misma actualizacion.
        foreach (var touch in FingerTouch.activeTouches) {
            var phase = touch.phase;
            int id = touch.touchId;
            Vector2 p = touch.screenPosition;
            var gui = new Vector2(p.x, Screen.height - p.y);
            bool ended = phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled;
            if (phase == UnityEngine.InputSystem.TouchPhase.Began) {
                var hit = HitButton(gui);
                if (hit.HasValue) { Press(hit.Value); continue; }
                if (p.x < Screen.width * .45f && moveId < 0) { moveId = id; moveOrigin = movePoint = p; }
                else if (lookId < 0) lookId = id;
            }
            if (id == moveId) {
                moveSeen = !ended;
                movePoint = p;
            } else if (id == lookId) {
                lookSeen = !ended;
                if (!ended) Look += touch.delta;
            }
        }
        if (!moveSeen) moveId = -1;
        if (!lookSeen) lookId = -1;
        float radius = StickRadius * Ui.Scale;
        Move = moveId >= 0 ? Vector2.ClampMagnitude((movePoint - moveOrigin) / radius, 1) : Vector2.zero;
    }

    static Action? HitButton(Vector2 gui) {
        var safe = SafeGuiRect();
        float s = ButtonScale(safe);
        foreach (var a in Actions) {
            if (!Visible(a)) continue;
            var rect = ButtonRect(a, safe, s);
            float radius = rect.width * .5f;
            if ((gui - rect.center).sqrMagnitude <= radius * radius) return a;
        }
        return null;
    }

    void Press(Action action) {
        if (ChapterManager.Instance != null && ChapterManager.Instance.Busy) return;
        if (action != Action.Interact && action != Action.Pause &&
            ((player != null && (player.InputLocked || player.Trapped)) ||
             (ObjectiveManager.Instance != null && ObjectiveManager.Instance.InDialogue))) return;
        switch (action) {
            case Action.Interact: InteractPressed = true; break;
            case Action.Light: LightPressed = Equipment.Flashlight; break;
            case Action.Crouch:
                // Si un techo impide levantarse, un segundo toque reintenta en lugar de alternar el estado pendiente.
                CrouchHeld = player == null ? !CrouchHeld : !player.Crouched;
                break;
            case Action.Run: RunHeld = !RunHeld; break;
            case Action.Jump: JumpPressed = true; break;
            case Action.Goggles: GogglesPressed = true; break;
            case Action.Antidote: AntidotePressed = true; break;
            case Action.Dose: DosePressed = true; break;
            case Action.Stone: StonePressed = true; break; case Action.Gps: GpsPressed=true;break;
            default: PausePressed = true; break;
        }
    }

    public void Draw() {
        if (!Enabled) return;
        var safe = SafeGuiRect();
        float s = ButtonScale(safe);
        foreach (var a in Actions) {
            if (!Visible(a)) continue;
            var rect = ButtonRect(a, safe, s);
            var icon = ButtonIcon(a);
            bool blocked = a == Action.Crouch && player != null && player.StandBlocked;
            bool active = a == Action.Gps && player && player.GpsDevice && player.GpsDevice.IsOpen || a == Action.Crouch && player != null && player.Crouched ||
                          a == Action.Run && RunHeld && (player == null || !player.Crouched) ||
                          a == Action.Light && Equipment.Flashlight && player != null &&
                          player.flashlight != null && player.flashlight.enabled;
            DrawAction(rect, icon, blocked ? "TECHO BAJO" : Label(a), active, blocked,
                a == Action.Light && (!Equipment.Flashlight || Equipment.FlashlightCharge <= 0), a == Action.Pause, s);
        }
        if (moveId >= 0) {
            float radius = StickRadius * Ui.Scale;
            var center = new Vector2(moveOrigin.x, Screen.height - moveOrigin.y);
            var baseRect = new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2);
            if (!DrawIcon(baseRect, joystickBase))
                Ui.Fill(baseRect, new Color(1, 1, 1, .08f));
            var knob = center + new Vector2(Move.x, -Move.y) * radius;
            var knobRect = new Rect(knob.x - radius * .35f, knob.y - radius * .35f, radius * .7f, radius * .7f);
            if (!DrawIcon(knobRect, joystickKnob))
                Ui.Fill(knobRect, new Color(1, 1, 1, .3f));
        }
    }

    void DrawAction(Rect rect, Texture2D icon, string label, bool active, bool blocked, bool unavailable, bool pause, float s) {
        var old = GUI.color;
        GUI.color = active ? new Color(.22f, .19f, .12f, .86f) : new Color(.025f, .030f, .034f, .76f);
        GUI.DrawTexture(rect, circle);
        GUI.color = blocked ? new Color(1, .57f, .26f, .95f) : active ? new Color(.98f, .82f, .45f, .95f) : new Color(.89f, .87f, .79f, .74f);
        GUI.DrawTexture(rect, rim);
        GUI.color = unavailable ? new Color(1, 1, 1, .42f) : Color.white;
        if (icon != null) {
            float size = rect.width * .56f;
            DrawIcon(new Rect(rect.center.x - size / 2, rect.y + rect.height * .12f, size, size), icon);
        } else if (pause) {
            Ui.Fill(new Rect(rect.center.x - 11 * s, rect.y + 24 * s, 6 * s, 35 * s), Color.white);
            Ui.Fill(new Rect(rect.center.x + 5 * s, rect.y + 24 * s, 6 * s, 35 * s), Color.white);
        }
        var font = Ui.Label(Mathf.Max(1, Mathf.RoundToInt(12 * s)), TextAnchor.MiddleCenter, FontStyle.Bold);
        font.wordWrap = false;
        font.normal.textColor = !blocked ? Color.white : new Color(1, .73f, .44f);
        float y = (icon != null || pause) ? rect.y + rect.height * .69f : rect.center.y - 12 * s;
        GUI.Label(new Rect(rect.x + 4 * s, y, rect.width - 8 * s, 24 * s), label, font);
        GUI.color = old;
    }

    Texture2D ButtonIcon(Action action) {
        switch (action) {
            case Action.Interact: return hand;
            case Action.Stone: return stone;
            case Action.Run: return run;
            case Action.Jump: return jump;
            case Action.Crouch: return crouch;
            case Action.Light:
                if (!Equipment.Flashlight) return null;
                var light = player != null ? player.flashlight : null;
                if (light == null) return null;
                return light.enabled ? flashlightOn : flashlightOff;
            default: return null;
        }
    }

    static bool DrawIcon(Rect rect, Texture2D icon) {
        if (icon == null) return false;
        GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
        return true;
    }
}
}
