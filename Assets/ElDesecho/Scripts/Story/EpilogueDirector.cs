using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace ElDesecho {
// Epilogo: la linea de tiempo (Timeline + Cinemachine) mueve las camaras; este componente pone los subtitulos,
// hace crecer a la masa, abre su boca, la hace rugir, funde a negro y muestra los creditos.
// E, Esc o un toque saltan al final. Al terminar se marca el juego como completado y se vuelve al menu.
public sealed class EpilogueDirector : MonoBehaviour {
    [Serializable] public struct Line { public float at; public string text; }

    public PlayableDirector director;
    public Line[] lines = new Line[0];
    public Transform grower;
    public float growFrom = 34, growTo = 41, roarAt = 43, blackAt = 46, creditsLength = 12;
    public AudioClip roar;
    public SkinnedMeshRenderer mouth;

    public float Time01 => director != null ? (float)director.time : 0;
    public bool Finished { get; private set; }

    float creditsStart = -1, variantStart;
    GameEnding variant;
    bool roared;
    AudioSource source;
    Texture2D endingFrame;
    RouteEndingShot endingShot;
    int mouthIndex = -1;

    const int EndingSequenceLength = 4;
    Texture2D[] endingSequence;
    float EndingSequenceStart => endingShot ? RouteEndingShot.Length : 0f;
    float VariantTimeout => endingSequence != null ? EndingSequenceStart + EndingSequenceLength + 5f : (endingShot ? 15f : 13f);

    static Texture2D[] LoadEndingSequence(GameEnding ending) {
        var frames = new Texture2D[EndingSequenceLength];
        for (int i = 0; i < frames.Length; i++) {
            frames[i] = Resources.Load<Texture2D>("Endings/Sequence/" + ending + "-" + (i + 1));
            if (!frames[i]) return null;
        }
        return frames;
    }

    static int EndingSequenceIndex(float elapsed) => Mathf.Clamp(Mathf.FloorToInt(elapsed), 0, EndingSequenceLength - 1);

    void DrawEndingCaption(float s, float w, float h, string title, string line, Color tint) {
        Ui.Fill(new Rect(0,h*.71f,w,h*.29f),new Color(.01f,.015f,.02f,.89f));
        var caption = Ui.Label(Mathf.RoundToInt(27*s),TextAnchor.MiddleCenter,FontStyle.Bold);
        caption.normal.textColor = tint;
        GUI.Label(new Rect(w*.06f,h*.72f,w*.88f,h*.06f),title,caption);
        var details = Ui.Label(Mathf.RoundToInt(18*s),TextAnchor.MiddleCenter);
        details.wordWrap = true;
        GUI.Label(new Rect(w*.13f,h*.79f,w*.74f,h*.12f),line,details);
        GUI.Label(new Rect(w*.04f,h*.93f,w*.92f,h*.05f),"Toca o pulsa E para volver al menú",Ui.Label(Mathf.RoundToInt(14*s),TextAnchor.MiddleCenter));
    }

    void Start() {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        source = gameObject.AddComponent<AudioSource>();
        variant = EndingOutcome.Current;
        if (variant != GameEnding.None && !ChapterManager.TestMode) {
            director?.Stop();
            variantStart = Time.unscaledTime;
            endingFrame = Resources.Load<Texture2D>("Endings/" + variant);
            endingShot=RouteEndingShot.Open(transform,variant,grower);
            endingSequence=LoadEndingSequence(variant);
            var endingVoice = Resources.Load<AudioClip>("Audio/Next/" + (variant switch {
                GameEnding.EscapeMadness => "EndingEscape",
                GameEnding.Captured => "EndingCaptured",
                _ => "EndingTransformed"
            }));
            if (endingVoice) source.PlayOneShot(endingVoice,.8f);
            return;
        }
        if (mouth != null)
            for (int i = 0; i < mouth.sharedMesh.blendShapeCount; i++)
                if (mouth.sharedMesh.GetBlendShapeName(i).EndsWith("MawOpen")) mouthIndex = i;
        director.Play();
    }

    public void Skip() {
        if (variant != GameEnding.None) { Finish(); return; }
        if (creditsStart < 0) {
            director.time = blackAt;
            director.Evaluate();
        } else creditsStart = -999;
    }

    void Update() {
        bool skip = !ChapterManager.TestMode && (Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
            || Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
        if (variant != GameEnding.None) {
            float elapsed=Time.unscaledTime-variantStart;
            if (variant==GameEnding.Captured&&endingShot&&!roared&&elapsed>=2.06f) { roared=true; if(roar)source.PlayOneShot(roar,.64f); }
            if ((skip && elapsed > .75f) || elapsed > VariantTimeout) Finish();
            return;
        }
        if (skip) Skip();
        float t = Time01;
        if (grower != null && t >= growFrom) {
            float k = Mathf.Clamp01((t - growFrom) / (growTo - growFrom));
            grower.localScale = Vector3.one * Mathf.Lerp(.6f, 1.5f, k);
            grower.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 20) * 4 * (1 - k * .5f), 0);
        }
        if (mouthIndex >= 0) mouth.SetBlendShapeWeight(mouthIndex, t >= roarAt - 1.5f ? 100 : 10);
        if (!roared && t >= roarAt) {
            roared = true;
            if (roar != null) source.PlayOneShot(roar, 1);
        }
        if (creditsStart < 0 && creditsStart > -900 && t >= blackAt) {
            creditsStart = Time.unscaledTime;
            director.Pause();
        }
        if (creditsStart > 0 && Time.unscaledTime - creditsStart > creditsLength || creditsStart <= -900) Finish();
    }

    void Finish() {
        if (Finished) return;
        Finished = true;
        if(SaveGame.InMemoryQa)return; PlayerPrefs.SetInt("eldesecho.completado", 1);
        PlayerPrefs.Save();
        ChapterManager.Instance?.ToMenu();
    }

    void DrawVariant(float s, float w, float h) {
        var (title, line, tint) = variant switch {
            GameEnding.EscapeMadness => ("FINAL 1: AFUERA", "Salí. Pero cada noche vuelvo a oírlo bajo el piso. Me dicen que no hay nada. Yo sigo oyéndolo.", new Color(.44f,.66f,.83f)),
            GameEnding.Captured => ("FINAL 2: BAJO TIERRA", "No llegué al amanecer. La criatura me alcanzó. Ya no veo la salida.", new Color(.78f,.23f,.2f)),
            _ => ("FINAL 3: OTRO DESECHO", "Sentí que la gota seguía bajo mi piel. Al llegar a la ciudad, ya no reconocía mi propio cuerpo.", new Color(.46f,.83f,.37f))
        };
        float t=Time.unscaledTime-variantStart;
        if (endingSequence != null && t >= EndingSequenceStart) {
            float sequenceTime = t - EndingSequenceStart;
            bool showingCaption = sequenceTime >= EndingSequenceLength;
            if (Event.current.type == EventType.Repaint) {
                GUI.DrawTexture(new Rect(0,0,w,h),endingSequence[EndingSequenceIndex(sequenceTime)],ScaleMode.ScaleAndCrop,false);
            }
            if (showingCaption) DrawEndingCaption(s,w,h,title,line,tint);
            return;
        }
        if(!endingShot)Ui.Fill(new Rect(0,0,w,h),new Color(.02f,.022f,.024f));
        if(endingShot||endingFrame) {
            if(!endingShot){
                float zoom=.052f*Mathf.Clamp01(t/9f);
                GUI.DrawTexture(new Rect(-w*zoom,-h*zoom,w*(1+2*zoom),h*(1+2*zoom)),endingFrame,ScaleMode.ScaleAndCrop);
            }
            float dark=Mathf.Clamp01(1-t/.55f);
            if(endingShot && variant==GameEnding.Transformed)dark=Mathf.Max(dark,Mathf.Clamp01(1-Mathf.Abs(t-6.94f)/.28f));
            if(endingShot && variant==GameEnding.Captured)dark=Mathf.Max(dark,.82f*Mathf.Clamp01(1-Mathf.Abs(t-3.40f)/.25f));
            if(dark>0)Ui.Fill(new Rect(0,0,w,h),new Color(0,0,0,dark));
            if(t<(endingShot?RouteEndingShot.Length:5.2f))return;
            Ui.Fill(new Rect(0,h*.71f,w,h*.29f),new Color(.01f,.015f,.02f,.89f));
            var caption=Ui.Label(Mathf.RoundToInt(27*s),TextAnchor.MiddleCenter,FontStyle.Bold);
            caption.normal.textColor=tint;
            GUI.Label(new Rect(w*.06f,h*.72f,w*.88f,h*.06f),title,caption);
            var details=Ui.Label(Mathf.RoundToInt(18*s),TextAnchor.MiddleCenter);
            details.wordWrap=true;
            GUI.Label(new Rect(w*.13f,h*.79f,w*.74f,h*.12f),line,details);
            GUI.Label(new Rect(w*.04f,h*.93f,w*.92f,h*.05f),"Toca o pulsa E para volver al menu",Ui.Label(Mathf.RoundToInt(14*s),TextAnchor.MiddleCenter));
            return;
        }
        var big = Ui.Label(Mathf.RoundToInt(42*s),TextAnchor.MiddleCenter,FontStyle.Bold);
        big.normal.textColor = tint;
        var body = Ui.Label(Mathf.RoundToInt(23*s),TextAnchor.MiddleCenter);
        body.wordWrap = true;
        GUI.Label(new Rect(w*.08f,h*.23f,w*.84f,h*.17f),title,big);
        GUI.Label(new Rect(w*.14f,h*.41f,w*.72f,h*.24f),line,body);
        GUI.Label(new Rect(0,h*.75f,w,h*.1f),"Toca o pulsa E para volver al menú",Ui.Label(Mathf.RoundToInt(17*s),TextAnchor.MiddleCenter));
    }

    void OnGUI() {
        float s = Ui.Scale, w = Screen.width, h = Screen.height;
        if (variant != GameEnding.None) {
            DrawVariant(s,w,h);
            return;
        }
        float t = Time01;
        if (creditsStart > 0 || t >= blackAt - 1) {
            float a = creditsStart > 0 ? 1 : Mathf.Clamp01(t - (blackAt - 1));
            Ui.Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, a));
            if (creditsStart > 0) {
                float k = Time.unscaledTime - creditsStart;
                var big = Ui.Label(Mathf.RoundToInt(54 * s), TextAnchor.MiddleCenter, FontStyle.Bold);
                var small = Ui.Label(Mathf.RoundToInt(22 * s), TextAnchor.MiddleCenter);
                float y = h * .7f - k * 40 * s;
                GUI.Label(new Rect(0, y, w, 80 * s), "EL DESECHO", big);
                string[] credits = { "Historia y direccion: Equipo Tecsup", "Diseno de la criatura: Equipo Tecsup", "Desarrollo: Equipo Tecsup con Claude", "Hecho con Unity", "", "Gracias por jugar" };
                for (int i = 0; i < credits.Length; i++) GUI.Label(new Rect(0, y + (110 + i * 40) * s, w, 36 * s), credits[i], small);
            }
        }
        string line = null;
        foreach (var l in lines) if (t >= l.at && t < l.at + Mathf.Max(3.5f, l.text.Length * .07f)) line = l.text;
        if (line != null && creditsStart < 0) {
            var box = new Rect(w * .1f, h - 150 * s, w * .8f, 100 * s);
            Ui.Fill(box, new Color(0, 0, 0, .6f));
            GUI.Label(box, line, Ui.Label(Mathf.RoundToInt(22 * s), TextAnchor.MiddleCenter));
        }
        if (!TouchControls.Enabled) GUI.Label(new Rect(w - 220 * s, h - 34 * s, 210 * s, 30 * s), "E · saltar", Ui.Label(Mathf.RoundToInt(15 * s), TextAnchor.MiddleRight));
    }
}
}
