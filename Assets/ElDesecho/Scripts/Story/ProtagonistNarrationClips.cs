using System.Collections.Generic;
using UnityEngine;

namespace ElDesecho {
// Solo líneas que dice el propio periodista. Autoridad: el subtítulo que está activo.
public static class ProtagonistNarrationClips {
    static readonly Dictionary<string,string> paths = new(System.StringComparer.Ordinal) {
        { "Todo se tiñó de rojo. La alarma me retumba en los oídos.", "C1-Alarma" },
        { "Me golpeó. No puedo ponerme de pie.", "C1-Caida" },
        { "Se me cayó la linterna. La oí rodar, pero no la veo.", "C1-Linterna" },
        { "Algo golpeó la puerta de mantenimiento detrás de mí. No puedo volver.", "C2-PuertaDetras" }
    };

    public static bool TryPath(string text,out string path) {
        path=null;
        if(string.IsNullOrEmpty(text) || !paths.TryGetValue(text,out var name)) return false;
        path="Audio/Voices/Protagonist/"+name;
        return true;
    }

    public static AudioClip Load(string text) => TryPath(text,out var path) ? Resources.Load<AudioClip>(path) : null;
}
}
