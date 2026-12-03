using UnityEngine;

namespace ElDesecho {
[RequireComponent(typeof(Rigidbody))]
public sealed class ThrownStone : MonoBehaviour {
    public float radius = 11, loudRadius = 15;
    bool landed;
    Vector3 previous;
    Rigidbody body;
    static AudioClip clack, splash, dryOverride;
    static bool lookedUpDry;
    static AudioClip[] impacts;

    void Awake() {
        body = GetComponent<Rigidbody>();
        previous = body.position;
    }

    void Start() => Destroy(gameObject, 10);

    void FixedUpdate() {
        if (landed) return;
        var now = body.position;
        if (SewerWaterFx.Crossing(previous, now, out var point)) LandInWater(point);
        previous = now;
    }

    void OnCollisionEnter(Collision hit) {
        if (landed || hit.collider.GetComponentInParent<FirstPersonController>() != null) return;
        var contact = hit.GetContact(0);
        if (SewerWaterFx.Crossing(previous, contact.point, out var water)) {
            LandInWater(water);
            return;
        }
        landed = true;
        var renderer = hit.collider.GetComponent<Renderer>();
        string surface = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "";
        bool metal = surface.Contains("Metal") || surface.Contains("Oxido") || surface.Contains("Mesa");
        if (contact.normal.y > .55f && hit.relativeVelocity.magnitude > 1f)
            body.linearVelocity = Vector3.ProjectOnPlane(body.linearVelocity, contact.normal) * .55f
                + contact.normal * Mathf.Min(.9f, hit.relativeVelocity.magnitude * .22f);
        if (impacts == null) impacts = Resources.LoadAll<AudioClip>("Audio/Impactos");
        var choices = System.Array.FindAll(impacts, c => c.name.StartsWith(metal ? "impactMetal" : "impactMining"));
        if (!lookedUpDry) { lookedUpDry = true; dryOverride = Resources.Load<AudioClip>("Audio/Next/StoneDry"); }
        if (clack == null) clack = Sounds.Thump("Piedra");
        Finish(contact.point, metal ? loudRadius : radius,
            !metal && dryOverride ? dryOverride : choices.Length > 0 ? choices[Random.Range(0, choices.Length)] : clack, metal ? 1f : .8f);
    }

    void LandInWater(Vector3 point) {
        if (landed) return;
        landed = true;
        body.linearVelocity *= .23f;
        body.angularVelocity *= .3f;
        SewerWaterFx.Impact(point);
        if (splash == null) splash = Resources.Load<AudioClip>("Audio/Next/StoneWater") ?? Sounds.Noise("Chapoteo", .32f, .45f);
        Finish(point, loudRadius, splash, .75f);
        Destroy(gameObject, 2f);
    }

    static void Finish(Vector3 point, float distance, AudioClip sound, float volume) {
        if (sound) AudioSource.PlayClipAtPoint(sound, point, volume);
        Noise.EmitDistraction(point, distance);
        StoryEvents.Raise("piedra-lanzada");
    }
}
}
