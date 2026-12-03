using UnityEngine;

namespace ElDesecho {
// Sonidos reales del entorno (Resources/Audio):
// - Gotas que caen cerca del jugador cada pocos segundos, en un punto al azar a su alrededor.
// - Grunidos de El Deshecho de vez en cuando, desde donde esta: ayudan a saber por donde anda.
// Los grunidos no avisan a la criatura (no pasan por Noise), asi no investiga sus propios sonidos.
public sealed class AmbientSounds : MonoBehaviour {
    public bool drips = true;
    public Vector2 dripEvery = new(2.5f, 7f), growlEvery = new(9f, 18f);
    public float dripVolume = .55f, growlVolume = .9f;
    AudioClip[] dripClips, growlClips;
    AudioSource dripSource;
    float nextDrip, nextGrowl;

    void Start() {
        dripClips = Resources.LoadAll<AudioClip>("Audio/Gotas");
        growlClips = Resources.LoadAll<AudioClip>("Audio/Criatura");
        dripSource = new GameObject("Gotas").AddComponent<AudioSource>();
        dripSource.transform.SetParent(transform, false);
        dripSource.spatialBlend = 1;
        dripSource.rolloffMode = AudioRolloffMode.Linear;
        dripSource.minDistance = 1;
        dripSource.maxDistance = 14;
        nextDrip = Time.time + Random.Range(dripEvery.x, dripEvery.y);
        nextGrowl = Time.time + Random.Range(growlEvery.x, growlEvery.y);
    }

    void Update() {
        var player = FirstPersonController.Current;
        if (player == null) return;
        if (drips && dripClips.Length > 0 && Time.time >= nextDrip) {
            nextDrip = Time.time + Random.Range(dripEvery.x, dripEvery.y);
            var offset = Random.insideUnitCircle.normalized * Random.Range(2f, 7f);
            dripSource.transform.position = player.transform.position + new Vector3(offset.x, 2.2f, offset.y);
            dripSource.pitch = Random.Range(.85f, 1.15f);
            dripSource.PlayOneShot(dripClips[Random.Range(0, dripClips.Length)], dripVolume);
        }
        if (growlClips.Length > 0 && Time.time >= nextGrowl) {
            nextGrowl = Time.time + Random.Range(growlEvery.x, growlEvery.y);
            foreach (var c in FindObjectsByType<CreatureBrain>(FindObjectsSortMode.None)) {
                if (c.State is CreatureState.Dormant or CreatureState.Scripted or CreatureState.Stunned) continue;
                if (Vector3.Distance(c.transform.position, player.transform.position) > 30) continue;
                var s = c.GetComponent<AudioSource>();
                if (s != null) s.PlayOneShot(growlClips[Random.Range(0, growlClips.Length)], growlVolume);
            }
        }
    }
}
}
