using System;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace ElDesecho {
public static class Chapter2Demo {
    static readonly bool Approach=Array.IndexOf(Environment.GetCommandLineArgs(),"-eldDemoPasadizo")>=0;
    public static readonly bool Enabled=Approach||Array.IndexOf(Environment.GetCommandLineArgs(),"-eldDemoC2")>=0;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Open() {
        if(!Enabled || SceneManager.GetActiveScene().name!=Chapters.MenuScene || !RouteCampaign.EarlyRoutesAvailable)return;
        var chapters=ChapterManager.Instance;
        if(!chapters || chapters.Busy)return;
        new SaveGame {chapter=2, scene=Approach?RouteCampaign.ApproachScene:RouteCampaign.ForkScene,
            spawn=Approach?RouteCampaign.ApproachSpawn:"llegada", step=0, flashlight=true,
            gps=false, goggles=true, stones=0}.Store();
        SceneManager.sceneLoaded-=TuneFirstEncounter;
        SceneManager.sceneLoaded+=TuneFirstEncounter;
        chapters.Continue();
        Debug.Log("ELDESECHO_DEMO_C2_READY (isolated memory-only save)");
    }
    static void TuneFirstEncounter(Scene scene,LoadSceneMode mode) {
        if(!scene.name.StartsWith("C2_Ruta_",StringComparison.Ordinal))return;
        var grid=UnityEngine.Object.FindAnyObjectByType<CellGrid>();
        var mob=UnityEngine.Object.FindAnyObjectByType<CreatureBrain>();
        var markers=GameObject.Find("Suministros de ruta");
        if(!grid||!mob||!markers||markers.transform.childCount<2)return;
        var a=grid.ToCell(markers.transform.GetChild(0).position);
        var b=grid.ToCell(markers.transform.GetChild(1).position);
        var path=grid.Path(a,b,true);
        if(path.Count<2)return;
        var near=path[Mathf.Min(path.Count-1,2)];
        mob.Teleport(grid.Center(near)+Vector3.up*.12f);
        mob.patrolArea=new[]{near,path[path.Count-1]};
        Debug.Log("ELDESECHO_DEMO_PATROL_READY "+scene.name+" stones="+a+" patrol="+near);
    }
}
}