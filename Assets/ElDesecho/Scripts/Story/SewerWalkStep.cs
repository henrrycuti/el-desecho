using UnityEngine;

namespace ElDesecho {
public sealed class SewerWalkStep : MonoBehaviour {
    public Interactable item;
    void Update() {
        var player=FirstPersonController.Current;
        var chapters=ChapterManager.Instance;
        if(!item||!item.Available||!player||!player.head||!chapters||chapters.Busy||
            player.InputLocked||Time.timeScale==0f)return;
        var point=item.transform.position;
        var offset=point-player.head.position;
        if(offset.sqrMagnitude>2.50f*2.50f)return;
        foreach(var hit in Physics.RaycastAll(player.head.position,offset.normalized,offset.magnitude,
                                             Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) {
            if(hit.collider.GetComponentInParent<FirstPersonController>()||
               hit.collider.transform.IsChildOf(item.transform))continue;
            return;
        }
        item.Use();
    }
}
}
