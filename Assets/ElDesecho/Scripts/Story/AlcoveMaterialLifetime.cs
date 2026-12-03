using UnityEngine;
namespace ElDesecho {
internal sealed class AlcoveMaterialLifetime : MonoBehaviour {
    internal Material owned;
    void OnDestroy() {
        if (owned) {
            if (Application.isPlaying) Destroy(owned);
            else DestroyImmediate(owned);
        }
    }
}
}
