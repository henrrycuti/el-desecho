using UnityEngine;

namespace ElDesecho {
public sealed class EndingSpill : MonoBehaviour {
    Light lamp;

    public static void Place(Vector3 position) {
        var go = new GameObject("Derrame del Deshecho - evita el goteo");
        go.transform.position = position;
        var collider = go.AddComponent<BoxCollider>();
        collider.size = new Vector3(1.2f,2.7f,1.45f);
        collider.center = Vector3.up * 1.25f;
        collider.isTrigger = true;
        var spill = go.AddComponent<EndingSpill>();
        spill.lamp = go.AddComponent<Light>();
        spill.lamp.color = new Color(.27f,.95f,.36f);
        spill.lamp.range = 3f;
        var drops = new GameObject("Gotas del techo");
        drops.transform.SetParent(go.transform,false);
        drops.transform.localPosition = Vector3.up * 2.6f;
        var ps = drops.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startColor = new Color(.3f,.84f,.25f,.8f);
        main.startSize = .075f;
        main.startLifetime = 1.25f;
        main.startSpeed = 0;
        main.gravityModifier = .42f;
        main.maxParticles = 24;
        var shape=ps.shape;
        shape.shapeType=ParticleSystemShapeType.Box;
        shape.scale=new Vector3(1.1f,.1f,1.3f);
        var em=ps.emission;
        em.rateOverTime=10f;
    }

    void Update() { if (lamp) lamp.intensity = 1.1f + Mathf.Sin(Time.time * 6) * .2f; }

    void OnTriggerEnter(Collider other) {
        if (!other.GetComponentInParent<FirstPersonController>() || EndingOutcome.Contaminated) return;
        EndingOutcome.Contaminate();
        ObjectiveManager.Instance?.Say("Una gota me cayó en el brazo. Está ardiendo.");
    }
}
}
