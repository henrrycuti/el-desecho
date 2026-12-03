using System;
using UnityEngine;

namespace ElDesecho {
// Partida guardada: capitulo alcanzado, ultimo punto de control (escena, punto de aparicion y objetivo) y equipo.
[Serializable]
public sealed class SaveGame {
    const string Key = "eldesecho.partida";
    public int chapter;
    public StoryRoute route;
    public string scene, spawn;
    public int step;
    public bool flashlight = true, gps = true, file, goggles, key, antidote;
    public bool adrenaline;
    public int progressionVersion;
    public int doses, stones;
    public int batteryVersion; public string[] pickedBatteries;
    public float flashlightSeconds, gpsSeconds;

#if UNITY_EDITOR
    public static readonly bool InMemoryQa=Chapter2Demo.Enabled || Array.IndexOf(Environment.GetCommandLineArgs(),"-eldQuickQA")>=0;
#else
    public static readonly bool InMemoryQa=Chapter2Demo.Enabled;
#endif
    static string qaSave;
    public static bool Exists => InMemoryQa ? qaSave!=null : PlayerPrefs.HasKey(Key);

    public static SaveGame Load() {
        try {
            var text = InMemoryQa ? qaSave ?? "" : PlayerPrefs.GetString(Key, "");
            if (text.Length > 0) return JsonUtility.FromJson<SaveGame>(text);
        } catch (Exception e) {
            Debug.LogWarning("Partida guardada ilegible: " + e.Message);
        }
        return null;
    }

    public void Store() {
        if(InMemoryQa){qaSave=JsonUtility.ToJson(this);return;} PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }

    public static void Clear() {
        if(InMemoryQa){qaSave=null;return;} PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }
}
}
