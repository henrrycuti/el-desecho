using UnityEngine;

namespace ElDesecho {
public static class GameAccess {
    const string SensitivityKey = "eldesecho.sensibilidad", ButtonsKey = "eldesecho.botones",
        BrightnessKey = "eldesecho.brillo", SubtitlesKey = "eldesecho.subtitulos";
    public static float Sensitivity { get; private set; } = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 1), .5f, 1.8f);
    public static float Buttons { get; private set; } = Mathf.Clamp(PlayerPrefs.GetFloat(ButtonsKey, 1), .88f, 1.12f);
    public static float Brightness { get; private set; } = Mathf.Clamp(PlayerPrefs.GetFloat(BrightnessKey, 0), 0, 1.2f);
    public static float Subtitles { get; private set; } = Mathf.Clamp(PlayerPrefs.GetFloat(SubtitlesKey, 1), 1, 1.45f);

    public static void SetSensitivity(float value) => Sensitivity = Store(SensitivityKey, value, .5f, 1.8f);
    public static void SetButtons(float value) => Buttons = Store(ButtonsKey, value, .88f, 1.12f);
    public static void SetBrightness(float value) => Brightness = Store(BrightnessKey, value, 0, 1.2f);
    public static void SetSubtitles(float value) => Subtitles = Store(SubtitlesKey, value, 1, 1.45f);

    static float Store(string key, float value, float min, float max) {
        value = Mathf.Clamp(value, min, max);
        PlayerPrefs.SetFloat(key, value);
        PlayerPrefs.Save();
        return value;
    }
}
}