using System.Collections.Generic;
using UnityEngine;

namespace ElDesecho {
// Musica adaptativa. El clip final se instala aparte con su credito.
public sealed class ThreatMusic : MonoBehaviour {
    public float hearRange = 22, fadeSpeed = .6f;
    public int mood = 1;
    public float ambientVolume = .32f;
    const float MaxMusicDuck=.94f;
    static readonly HashSet<ThreatMusic> active = new();
    AudioSource chase, ambient;
    float sceneMusicGain=1f;

    public static float ExplorationGain {
        get {
            float gain=1f;
            foreach(var source in active) {
                if(source && source.chase && source.chase.clip)
                    gain=Mathf.Min(gain,source.sceneMusicGain);
            }
            return gain;
        }
    }

    void OnEnable() => active.Add(this);
    void OnDisable() {
        active.Remove(this);
        sceneMusicGain=1f;
        blend=0f;
        if(chase) chase.volume=0f;
        if(ambient) ambient.volume=ambientVolume;
    }
    float blend, nextScan, proximity;
    float scriptedRate = 1f;
    bool scripted, endingFade;
    public void ScriptedPursuit(float pitch) { scripted=true; endingFade=false; scriptedRate=pitch; }
    public void EndScriptedPursuit() { scripted=false; endingFade=true; }
    bool pursuing, hasChaseTrack;

    void Start() {
        var chosen = Resources.Load<AudioClip>("Audio/Next/DesertStorm");
        hasChaseTrack = chosen != null;
        // No se sustituye la pista elegida: sin el archivo se conservan solo
        // los tambores existentes durante una persecucion activa.
        chase = Make(chosen, 0f);
        if (mood > 0) ambient = Make(Music(mood) ?? Ambient(mood), ambientVolume);
    }

    static AudioClip Music(int mood) => mood switch {
        1 => Resources.Load<AudioClip>("Audio/Musica/exploracion"),
        2 or 4 => Resources.Load<AudioClip>("Audio/Musica/tension_a"),
        3 or 5 => Resources.Load<AudioClip>("Audio/Musica/tension_b"),
        _ => null,
    };

    AudioSource Make(AudioClip clip, float volume) {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.volume = volume;
        source.spatialBlend = 0;
        if (clip) source.Play();
        return source;
    }

    void Scan() {
        proximity = 0;
        pursuing = false;
        var player = FirstPersonController.Current;
        if (!player) return;
        float range = Mathf.Max(1f, hearRange);
        foreach (var creature in FindObjectsByType<CreatureBrain>(FindObjectsSortMode.None)) {
            if (creature.State is CreatureState.Dormant or CreatureState.Stunned) continue;
            float distance = Vector3.Distance(creature.transform.position, player.transform.position);
            proximity = Mathf.Max(proximity, Mathf.Clamp01(1f - distance / range));
            pursuing |= creature.State == CreatureState.Chase && distance < range * 1.35f;
        }
    }

    void Update() {
        if (Time.time >= nextScan) { Scan(); nextScan = Time.time + .12f; }
        var pressure = hasChaseTrack ? Mathf.InverseLerp(.18f, .90f, proximity) : 0f;
        float target = endingFade?0f:scripted||pursuing?Mathf.Max(.74f,pressure):pressure;
        float delta = Time.deltaTime;
        blend = Mathf.MoveTowards(blend, target, delta * (target > blend ? 2.1f : Mathf.Max(.35f, fadeSpeed)));
        float eased = Mathf.SmoothStep(0f, 1f, blend);
        chase.volume = eased * (hasChaseTrack ? .62f : .55f);
        // La velocidad responde a la distancia de forma independiente del volumen.
        float desiredRate = hasChaseTrack ? Mathf.Lerp(.88f, 1.16f, proximity) : Mathf.Lerp(1f, 1.17f, proximity);
        chase.pitch = Mathf.MoveTowards(chase.pitch,scripted?Mathf.Max(scriptedRate,desiredRate):desiredRate,delta*.65f);
        sceneMusicGain=chase.clip ? 1f-eased*MaxMusicDuck : 1f;
        if (ambient) ambient.volume = ambientVolume * sceneMusicGain;
    }

    // Ambiente original de 32 s que se repite: zumbido grave, cuerdas lentas desafinadas,
    // golpes metalicos lejanos con eco y goteo. Cada "mood" usa otra nota y otro ritmo.
    static AudioClip Ambient(int mood) {
        const int rate = 22050;
        const float length = 32;
        int n = (int)(rate * length);
        var data = new float[n];
        var rnd = new System.Random(mood * 977);
        float root = mood switch { 1 => 41.2f, 2 => 36.7f, 3 => 43.65f, 4 => 38.9f, 5 => 46.25f, _ => 32.7f };
        // Intervalos de las cuerdas: quinta, octava, segunda menor (disonancia).
        float[] ratios = { 1, 1.5f, 2, 2.12f, 3 };
        for (int i = 0; i < n; i++) {
            float t = i / (float)rate;
            float loop = 2 * Mathf.PI * t / length;
            float drone = Mathf.Sin(2 * Mathf.PI * root * t) * .3f + Mathf.Sin(2 * Mathf.PI * root * .5f * t) * .2f;
            float strings = 0;
            for (int k = 0; k < ratios.Length; k++) {
                float f = root * 2 * ratios[k];
                float swell = .5f + .5f * Mathf.Sin(loop * (k + 1) + k * 1.7f);
                // Dos osciladores algo desafinados por voz (efecto coro).
                strings += (Mathf.Sin(2 * Mathf.PI * f * t) + Mathf.Sin(2 * Mathf.PI * f * 1.004f * t + k)) * swell * swell * .06f;
            }
            data[i] = drone * (.8f + .2f * Mathf.Sin(loop * 2)) + strings;
        }
        // Golpes metalicos lejanos: tono inarmonico que decae, con dos ecos.
        int hits = 3 + mood % 3;
        for (int h = 0; h < hits; h++) {
            int at = (int)(rnd.NextDouble() * (n - rate * 4));
            float f = 140 + (float)rnd.NextDouble() * 260;
            for (int echo = 0; echo < 3; echo++) {
                int start = at + echo * (int)(rate * .37f);
                float gain = .22f * Mathf.Pow(.45f, echo);
                for (int j = 0; j < rate * 2.5f && start + j < n; j++) {
                    float k = j / (float)rate;
                    float tone = Mathf.Sin(2 * Mathf.PI * f * k) + .6f * Mathf.Sin(2 * Mathf.PI * f * 2.76f * k) + .3f * Mathf.Sin(2 * Mathf.PI * f * 5.4f * k);
                    data[start + j] += tone * Mathf.Exp(-k * 2.2f) * gain;
                }
            }
        }
        // Goteo: gotas cortas y agudas.
        for (int d = 0; d < 9; d++) {
            int at = (int)(rnd.NextDouble() * (n - rate));
            float f = 900 + (float)rnd.NextDouble() * 700;
            for (int j = 0; j < rate * .12f; j++) {
                float k = j / (float)rate;
                data[at + j] += Mathf.Sin(2 * Mathf.PI * (f + k * 3000) * k) * Mathf.Exp(-k * 45) * .08f;
            }
        }
        // Normalizar y suavizar el empalme del bucle.
        float peak = .001f;
        foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
        int fade = rate / 4;
        for (int i = 0; i < n; i++) {
            data[i] = data[i] / peak * .8f;
            if (i < fade) data[i] *= i / (float)fade;
            if (i > n - fade) data[i] *= (n - i) / (float)fade;
        }
        var clip = AudioClip.Create("Ambiente" + mood, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

}
}
