using UnityEngine;

namespace ElDesecho {
public sealed class StreetRainAudio : MonoBehaviour {
    public const string ResourcePath = "Audio/LluviaCalle";
    AudioSource source;

    public AudioSource Configure() {
        if (source) return source;
        var clip=Resources.Load<AudioClip>(ResourcePath);
        if (!clip) return null;
        source=gameObject.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.clip=clip;
        source.loop=true;
        source.spatialBlend=0;
        source.volume=0;
        source.priority=160;
        return source;
    }

    public static float MixVolume(bool transition,bool reading) => transition ? 0f : reading ? .075f : .18f;

    void Start() {
        if (!ChapterManager.TestMode && Configure()) source.Play();
    }

    void Update() {
        if (!source) return;
        var chapter=ChapterManager.Instance;
        var objectives=ObjectiveManager.Instance;
        float target=MixVolume(chapter && chapter.Busy, objectives && !string.IsNullOrEmpty(objectives.Subtitle));
        source.volume=Mathf.MoveTowards(source.volume,target,Time.unscaledDeltaTime*.65f);
    }

    void OnDisable() { if(source) source.Stop(); }
}
}
