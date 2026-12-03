using UnityEngine;

namespace ElDesecho {
public sealed class RouteEncounter : MonoBehaviour {
    public CreatureBrain hunter;
    public Transform releasePoint;
    public string releaseOn;
    bool released;
    void OnEnable()=>StoryEvents.Raised+=OnRoute;
    void OnDisable()=>StoryEvents.Raised-=OnRoute;
    void OnRoute(string id) {
        if (released || id!=releaseOn || !hunter || !releasePoint || !FirstPersonController.Current) return;
        released=true;
        hunter.Ambush(releasePoint.position,FirstPersonController.Current.transform.position);
        hunter.Hunting=true;
    }
}
}