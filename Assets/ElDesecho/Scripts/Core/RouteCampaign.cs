using UnityEngine;
namespace ElDesecho {
public enum StoryRoute { Unselected, Ventilation, Service, Drainage }

public static class RouteCampaign {
    public const string ForkScene="C3_Bifurcacion";
    public const string ApproachScene="C2_TresCaminos";
    public const string ApproachSpawn="suministros";
    public const string ChoicePrefix="ruta-elegida-";
    public const int First=2, Last=5;
    public const int LegacyForkChapter=3;
    public static readonly StoryRoute[] Routes={StoryRoute.Ventilation,StoryRoute.Service,StoryRoute.Drainage};
    public static string Sign(StoryRoute r)=>r switch {
        StoryRoute.Ventilation=>"Ventilación",
        StoryRoute.Service=>"Túnel de servicio",
        StoryRoute.Drainage=>"Drenaje",
        _=>"Bifurcación"
    };
    public static string Scene(StoryRoute r,int chapter)=>$"C{chapter}_Ruta_{r}";
    public static StoryRoute FromChoice(string id) {
        if (id==null || !id.StartsWith(ChoicePrefix,System.StringComparison.Ordinal))return StoryRoute.Unselected;
        return System.Enum.TryParse<StoryRoute>(id.Substring(ChoicePrefix.Length),out var r) && System.Array.IndexOf(Routes,r)>=0 ? r : StoryRoute.Unselected;
    }
    public static bool EarlyRoutesAvailable {
        get {
            if(!Application.CanStreamedLevelBeLoaded(ForkScene))return false;
            foreach(var route in Routes)
                if(!Application.CanStreamedLevelBeLoaded(Scene(route,First)))return false;
            return true;
        }
    }
    public static bool CanChooseAt(int chapter) => (chapter==First && EarlyRoutesAvailable) || chapter==LegacyForkChapter;
    public static Chapter Resolve(int index,StoryRoute route,bool legacy=false) {
        var old=Chapters.All[Mathf.Clamp(index,0,Chapters.All.Length-1)];
        if(legacy || index<First || index>Last)return old;
        if(route==StoryRoute.Unselected) {
            if(index==First && EarlyRoutesAvailable)
                return new Chapter("Capítulo 2: Las alcantarillas",ApproachScene,ApproachSpawn);
            // Legacy snapshots already saved at the start of Chapter 3 still have a usable fork.
            if(index==LegacyForkChapter && Application.CanStreamedLevelBeLoaded(ForkScene))
                return new Chapter("Capítulo 3: La bifurcación",ForkScene,"llegada");
            return old;
        }
        var scene=Scene(route,index);
        string title=index==First ? Sign(route) : Titles(route)[index-LegacyForkChapter];
        return Application.CanStreamedLevelBeLoaded(scene)
            ? new Chapter($"Capítulo {index}: {title}",scene,"llegada") : old;
    }
    public static string[] Titles(StoryRoute r)=>r switch {
        StoryRoute.Ventilation=>new[]{"Respiración de la ciudad","El acceso de mantenimiento","Las primeras luces"},
        StoryRoute.Service=>new[]{"Túneles de servicio","La crecida","El último refugio"},
        _=>new[]{"El drenaje","La última dosis","Lo que sale conmigo"}
    };
    public static GameEnding Outcome(StoryRoute route)=>route switch {
        StoryRoute.Ventilation=>GameEnding.EscapeMadness,
        StoryRoute.Service=>GameEnding.Captured,
        StoryRoute.Drainage=>GameEnding.Transformed,
        _=>GameEnding.None
    };
}
}