using System.Collections;
using UnityEngine;

namespace ElDesecho {
// Muerte del jugador cuando El Deshecho lo atrapa:
// la criatura lo agarra, la camara se va hacia atras y hacia arriba, el jugador ve la boca abierta
// que baja sobre el, mordida (golpe, sacudida, crujido), negro y vuelta al ultimo punto seguro.
public sealed class DeathSequence : MonoBehaviour {
    CreatureBrain creature;
    FirstPersonController player;
    Transform mouth;
    float started, shake;
    Vector3 headStart;
    bool bitten;
    CaptureAvatar fallen;
    Vector3 revealFrom, revealEnd, revealAim;
    Quaternion revealRotation, creaturePose;
    float revealAt;
    Light revealFill;
    Camera revealCamera;
    float revealStartFov, revealEndFov;
    Renderer[] hiddenViewModels;
    const float RevealSeconds = 1.68f;

    public static void Play(CreatureBrain creature, FirstPersonController player) {
        if (player.GetComponent<DeathSequence>() != null) return;
        var d = player.gameObject.AddComponent<DeathSequence>();
        d.creature = creature;
        d.player = player;
    }

    IEnumerator Start() {
        started = Time.time;
        player.InputLocked = true;
        headStart = player.head.localPosition;
        mouth = FindHead(creature.transform);
        creature.Script(creature.transform.position);
        // La criatura se queda frente al jugador, a la distancia de sus brazos.
        var toPlayer = player.transform.position - creature.transform.position;
        toPlayer.y = 0;
        if (toPlayer.sqrMagnitude < .01f) toPlayer = -player.transform.forward;
        creature.transform.rotation = Quaternion.LookRotation(toPlayer.normalized);
        creature.PlayAttack();
        Hit(.6f);

        yield return new WaitForSeconds(2.1f);
        // Mordida.
        bitten = true;
        Hit(1.6f);
        Crunch();
        yield return new WaitForSeconds(.15f);
        if (!ChapterManager.TestMode && BeginReveal())
            yield return new WaitForSeconds(RevealSeconds + .52f);
        var manager = ChapterManager.Instance;
        if (manager != null && !manager.TryFinishCaughtByCreature()) manager.Caught(black: true);
    }

    bool BeginReveal() {
        var actor = player.transform;
        var enemy = creature.transform;
        var towardCreature = Vector3.ProjectOnPlane(enemy.position-actor.position,Vector3.up).normalized;
        if (towardCreature.sqrMagnitude < .001f) towardCreature = actor.forward;
        fallen = CaptureAvatar.Put(actor.position, towardCreature, actor, enemy);
        if (!fallen) return false;

        revealAt = Time.time;
        revealFrom = player.head.position;
        revealRotation = player.head.rotation;
        revealCamera=player.head.GetComponentInChildren<Camera>();
        revealStartFov=revealCamera ? revealCamera.fieldOfView : 68f;
        revealEnd=fallen.FrameFullBody(revealCamera,towardCreature,actor,enemy,out revealAim,out revealEndFov);
        // The FPS rig follows the camera and would otherwise cover the body in the wide shot.
        hiddenViewModels=System.Array.FindAll(player.head.GetComponentsInChildren<Renderer>(true),r=>r.enabled);
        foreach(var renderer in hiddenViewModels)renderer.enabled=false;
        creaturePose = enemy.rotation;
        var light = new GameObject("Luz breve de la captura");
        light.transform.SetParent(player.head,false);
        light.transform.localPosition = new Vector3(.1f,.1f,.4f);
        revealFill = light.AddComponent<Light>();
        revealFill.type = LightType.Point;
        revealFill.color = new Color(.64f,.76f,.85f);
        revealFill.range = 6f;
        revealFill.intensity = 0;
        revealFill.shadows = LightShadows.None;
        return true;
    }

    void UpdateReveal() {
        var t = Time.time-revealAt;
        float u = Mathf.SmoothStep(0,1,Mathf.Clamp01(t/RevealSeconds));
        var head = player.head;
        var wanted = Vector3.Lerp(revealFrom,revealEnd,u);
        if (u > .03f) wanted=CaptureAvatar.ConstrainCamera(revealAim,wanted,player.transform,creature.transform);
        head.position = wanted;
        if(revealCamera) revealCamera.fieldOfView=Mathf.Lerp(revealStartFov,revealEndFov,u);
        var delta = revealAim-head.position;
        if (delta.sqrMagnitude > .0001f)
            head.rotation = Quaternion.Slerp(revealRotation,Quaternion.LookRotation(delta,Vector3.up),u);
        revealFill.intensity = u * 2.6f;

        // A small weight shift and curious tilt reuse the existing attack finish; no new damage or effects.
        float turn = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t-.3f)/1.38f));
        creature.transform.rotation = creaturePose * Quaternion.Euler(-8*turn,5*turn,8*turn);
    }

    void OnDestroy() {
        if(revealCamera) revealCamera.fieldOfView=revealStartFov;
        if(hiddenViewModels!=null)foreach(var renderer in hiddenViewModels)if(renderer)renderer.enabled=true;
        if (fallen) Destroy(fallen.gameObject);
        if (revealFill) Destroy(revealFill.gameObject);
    }

    void Hit(float amount) {
        shake = Mathf.Max(shake, amount);
        player.Shake(amount);
    }

    // La camara la mueve este script despues del controlador (LateUpdate), asi manda sobre el.
    void LateUpdate() {
        if (player == null || creature == null) return;
        if (fallen) { UpdateReveal(); return; }
        float t = Time.time - started;
        var head = player.head;
        // 1) Te levanta y te echa hacia atras: la vista sube y se inclina.
        float lift = Mathf.SmoothStep(0, 1, t / .6f);
        head.localPosition = headStart + new Vector3(0, .25f * lift, -.25f * lift);
        // 2) Miras la boca que baja sobre ti.
        Vector3 target = mouth != null ? mouth.position : creature.transform.position + Vector3.up * 2.2f;
        target += Vector3.down * Mathf.SmoothStep(0, .5f, (t - .8f) / 1.2f);
        var look = Quaternion.LookRotation(target - head.position, Vector3.up);
        var wanted = look * Quaternion.Euler(0, 0, 14 * lift + (bitten ? 25 : 0));
        head.rotation = Quaternion.Slerp(head.rotation, wanted, 1 - Mathf.Exp(-(bitten ? 30 : 7) * Time.deltaTime));
        shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 1.5f);
        if (shake > 0) head.rotation *= Quaternion.Euler(Random.Range(-1f, 1f) * shake * 4, Random.Range(-1f, 1f) * shake * 4, 0);
        // La boca se acerca: la camara avanza un poco hacia ella antes de morder.
        if (!bitten && t > 1.2f) head.position = Vector3.Lerp(head.position, target, Time.deltaTime * .8f);
    }

    static Transform FindHead(Transform root) {
        Transform best = null;
        foreach (var t in root.GetComponentsInChildren<Transform>()) {
            string n = t.name.ToLowerInvariant();
            if (n.EndsWith("head") && !n.Contains("end") && !n.Contains("top")) return t;
            if (best == null && (n.Contains("jaw") || n.Contains("head"))) best = t;
        }
        return best;
    }

    // Crujido de mordida generado por codigo: golpe grave + ruido seco.
    void Crunch() {
        const int rate = 22050;
        var data = new float[rate / 2];
        var rnd = new System.Random(7);
        for (int i = 0; i < data.Length; i++) {
            float k = i / (float)rate;
            float thump = Mathf.Sin(2 * Mathf.PI * (70 - k * 60) * k) * Mathf.Exp(-k * 9);
            float crack = (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-k * 18) * (i % 900 < 450 ? 1 : .4f);
            data[i] = Mathf.Clamp(thump * .9f + crack * .7f, -1, 1);
        }
        var clip = AudioClip.Create("Mordida", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        var source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0;
        source.PlayOneShot(clip, 1);
    }
}
}
