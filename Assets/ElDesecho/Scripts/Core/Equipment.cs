namespace ElDesecho {
// Lo que lleva el periodista. Se guarda con cada punto de control.
public static class Equipment {
    public static bool Flashlight = true, Gps, Adrenaline, File, Goggles, Key, Antidote;
    // Dosis de adrenalina que se pueden usar a voluntad (capitulo 5).
    public static int AdrenalineDoses; // Legacy save / compatibility only.
    // Piedras para lanzar y distraer a El Deshecho (maximo MaxStones).
    public static int Stones;
    public const int MaxStones = 5;
    public const float FlashlightCapacity = 210f, GpsCapacity = 120f;
    static float flashlightSeconds = FlashlightCapacity, gpsSeconds = GpsCapacity;
    static readonly System.Collections.Generic.HashSet<string> pickedBatteries=new();
    public static bool PickedBattery(string id)=>pickedBatteries.Contains(id);
    public static bool RefillBattery(string id){
        if(!pickedBatteries.Add(id))return false;
        flashlightSeconds=System.Math.Min(FlashlightCapacity,flashlightSeconds+80);
        gpsSeconds=System.Math.Min(GpsCapacity,gpsSeconds+55);return true;
    }
    public static float FlashlightCharge => flashlightSeconds / FlashlightCapacity;
    public static float GpsCharge => gpsSeconds / GpsCapacity;

    public static void LoseGps() => Gps=false;
    public static void UseBatteries(float seconds, bool lightActive, bool gpsActive) {
        if (Flashlight && lightActive)
            flashlightSeconds = System.Math.Max(0f, flashlightSeconds - seconds);
        if (Gps && gpsActive)
            gpsSeconds = System.Math.Max(0f, gpsSeconds - seconds);
    }
    // Caminos falsos ya probados en el capitulo 2 (se marcan con una X en el cruce).
    public static bool ShortPathFailed, FloodPathFailed;

    public static void Reset() {
        Flashlight = true;
        Gps = true;
        flashlightSeconds = FlashlightCapacity;
        gpsSeconds = GpsCapacity;
        Adrenaline = File = Goggles = Key = Antidote = ShortPathFailed = FloodPathFailed = false;
        AdrenalineDoses = Stones = 0; pickedBatteries.Clear();
    }

    public static void Give(string item) {
        switch (item) {
            case "linterna": Flashlight = true; flashlightSeconds = FlashlightCapacity; break;
            case "gps": Gps = true; break;
            case "adrenalina": Adrenaline = true; break;
            case "archivo": File = true; break;
            case "gafas": Goggles = true; break;
            case "llave": Key = true; break;
            case "antidoto": Antidote = true; break;
            case "dosis": AdrenalineDoses++; break;
            case "piedra": Stones = System.Math.Min(MaxStones, Stones + 1); break;
        }
    }

    public static bool IsPersistentTool(string item) => item is "gafas" or "adrenalina" or "antidoto" or "linterna";

    public static bool PreserveTool(SaveGame save, string item) {
        switch (item) {
            case "gafas" when !save.goggles: save.goggles = true; return true;
            case "adrenalina" when !save.adrenaline: save.adrenaline = true; return true;
            case "antidoto" when !save.antidote: save.antidote = true; return true;
            case "linterna" when !save.flashlight:
                save.flashlight = true;
                save.flashlightSeconds = flashlightSeconds;
                return true;
            default: return false;
        }
    }

    public static void Store(SaveGame save) {
        save.flashlight = Flashlight;
        save.gps = Gps; save.pickedBatteries=new System.Collections.Generic.List<string>(pickedBatteries).ToArray();
        save.batteryVersion = 3;
        save.flashlightSeconds = flashlightSeconds;
        save.gpsSeconds = gpsSeconds;
        save.file = File;
        save.goggles = Goggles;
        save.key = Key;
        save.antidote = Antidote;
        save.adrenaline = Adrenaline;
        save.progressionVersion = 1;
        save.doses = AdrenalineDoses;
        save.stones = Stones;
    }

    public static void Restore(SaveGame save) {
        Flashlight = save.flashlight;
        pickedBatteries.Clear();
        if(save.pickedBatteries!=null)foreach(var id in save.pickedBatteries) pickedBatteries.Add(id);
        bool afterLabAmbush = save.chapter>=2 || save.scene=="C1_Laboratorio" && save.step>=5;
        Gps = !afterLabAmbush && (save.batteryVersion<3 || save.gps);
        flashlightSeconds = save.batteryVersion > 0 ? System.Math.Clamp(save.flashlightSeconds, 0f, FlashlightCapacity) : FlashlightCapacity;
        gpsSeconds = save.batteryVersion > 0 ? System.Math.Clamp(save.gpsSeconds, 0f, GpsCapacity) : GpsCapacity;
        File = save.file;
        Goggles = save.goggles || save.chapter>=2;
        Key = save.key;
        Antidote = save.antidote && (save.progressionVersion > 0 || save.chapter >= 4);
        AdrenalineDoses = save.doses;
        Stones = save.stones;
        Adrenaline = save.adrenaline || (save.progressionVersion == 0 && save.chapter >= 4);
    }
}
}
