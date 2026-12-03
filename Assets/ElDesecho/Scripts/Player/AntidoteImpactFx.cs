using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ElDesecho {
internal static class AntidoteImpactFx {
    static Material material;

    internal static void Play(CreatureBrain target, Vector3 origin) {
        if (!target) return;
        Vector3 chest = target.transform.position + Vector3.up * .92f;
        Vector3 towardPlayer = (origin - chest).normalized;
        if (towardPlayer.sqrMagnitude < .01f) towardPlayer = -target.transform.forward;
        Vector3 impact = chest + towardPlayer * .30f;
        // One spatial roar, from the existing creature audio. The hit does not emit AI noise.
        var roar = target.attackClip ? target.attackClip : target.alertClip;
        if (roar) AudioSource.PlayClipAtPoint(roar, chest, .74f);
        if (!material) {
            var shader = Resources.Load<Shader>("AntidoteDrops");
            if (!shader || !shader.isSupported) return;
            material = new Material(shader) {name="Gotas suaves de antidoto"};
        }
        var go = new GameObject("Salpicadura azul de antidoto");
        SceneManager.MoveGameObjectToScene(go, target.gameObject.scene);
        go.transform.position = impact;
        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.duration = .66f;
        main.startLifetime = .42f;
        main.gravityModifier = .40f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 16;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var curve = new Gradient();
        curve.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(.80f,0),new GradientAlphaKey(.6f,.5f),new GradientAlphaKey(0,1)});
        fade.color = curve;
        var draw = go.GetComponent<ParticleSystemRenderer>();
        draw.sharedMaterial=material;
        draw.renderMode=ParticleSystemRenderMode.Stretch;
        draw.velocityScale=.09f;
        draw.lengthScale=1.12f;
        draw.shadowCastingMode=ShadowCastingMode.Off;
        draw.receiveShadows=false;
        particles.Play();
        for(int i=0;i<14;i++) {
            var spread = Random.insideUnitSphere;
            var drop = new ParticleSystem.EmitParams {
                position=impact + spread*.10f,
                velocity=towardPlayer*Random.Range(.42f,1.04f) + spread*.95f + Vector3.up*.34f,
                startSize=Random.Range(.032f,.067f), startLifetime=Random.Range(.26f,.54f),
                startColor=Color.Lerp(new Color(.09f,.40f,1f,.67f), new Color(.34f,.71f,1f,.81f),Random.value)
            };
            particles.Emit(drop,1);
        }
        UnityEngine.Object.Destroy(go,1.2f);
    }
}
}