using UnityEngine;

namespace ElDesecho {
public enum GameEnding { None, EscapeMadness, Captured, Transformed }

public static class EndingOutcome {
    const string LastKey = "eldesecho.ultimo-final";
    const string MaskKey = "eldesecho.finales";
    public static bool Contaminated { get; private set; }
    public static GameEnding Current { get; private set; }
    public static GameEnding Last => (GameEnding) PlayerPrefs.GetInt(LastKey,0);
    public static void ResetAttempt() { Contaminated = false; Current = GameEnding.None; }
    public static void Contaminate() { Contaminated = true; }
    public static void LoadLast() { Current = Last; }
    public static GameEnding Decide(bool escaped, bool contaminated) =>
        !escaped ? GameEnding.Captured : contaminated ? GameEnding.Transformed : GameEnding.EscapeMadness;
    public static void Record(GameEnding outcome) {
        if (outcome == GameEnding.None) return;
        Current = outcome; if(SaveGame.InMemoryQa)return;
        PlayerPrefs.SetInt(LastKey,(int)outcome);
        PlayerPrefs.SetInt(MaskKey,PlayerPrefs.GetInt(MaskKey,0) | (1 << ((int)outcome-1)));
        PlayerPrefs.SetInt("eldesecho.completado",1);
        PlayerPrefs.Save();
    }
}

}
