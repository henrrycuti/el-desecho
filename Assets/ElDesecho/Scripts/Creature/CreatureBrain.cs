using System.Collections.Generic;
using UnityEngine;

namespace ElDesecho {
public enum CreatureState { Dormant, Patrol, Investigate, Chase, Stunned, Scripted }

// El Deshecho: ciego, caza por el oido. Patrulla respirando y arrastrandose (el jugador lo oye venir),
// va a investigar el ultimo ruido, persigue si el ruido es fuerte y cercano y se rinde tras un rato de silencio.
// Se mueve por las celdas del escenario (CellGrid) y no cabe en conductos ni escondites.
[RequireComponent(typeof(CharacterController))]
public sealed class CreatureBrain : MonoBehaviour {
    public float patrolSpeed = 1.3f, investigateSpeed = 2.2f, chaseSpeed = 3.7f;
    public float chaseHearing = 9, giveUpSeconds = 5, catchDistance = 1.25f, listenSeconds = 3.5f;
    [Tooltip("Celdas donde patrulla (vacio = todo el mapa).")]
    public Vector2Int[] patrolArea = new Vector2Int[0];
    public bool startDormant;
    public AudioClip breathClip, stepClip, alertClip, attackClip;

    public CreatureState State { get; private set; } = CreatureState.Patrol;
    public float LastHeardAt { get; private set; } = -100;
    public bool Harmless { get; set; }
    // Persecucion final: sabe donde esta el jugador aunque no haga ruido.
    public bool Hunting { get; set; }
    float huntRefresh;

    CharacterController body;
    Animator animator;
    AudioSource voice, steps, warnVoice;
    AudioClip warning;
    readonly List<Vector2Int> path = new();
    Vector3 target;
    float listenUntil, stunUntil, stepTimer, graceUntil;
    CellGrid grid;

    // These offsets animate a renderer-only child pivot. The CharacterController,
    // navigation root, attack range/damage and scripted camera remain untouched.
    public const float AttackAccentDuration = .58f;
    Transform attackVisualPivot;
    float attackVisualStart = -1f, attackClearance;
    readonly RaycastHit[] attackClearanceHits = new RaycastHit[12];

    void SetUpAttackVisual() {
        var visual = animator ? animator.transform : GetComponentInChildren<Renderer>(true)?.transform;
        if (!visual || visual == transform) return;
        while (visual.parent != transform) {
            visual = visual.parent;
            if (!visual) return;
        }
        if (visual.GetComponentInChildren<Collider>(true) || visual.GetComponentInChildren<Rigidbody>(true))
            return; // Never offset a collider on an unfamiliar prefab.
        int order = visual.GetSiblingIndex();
        attackVisualPivot = new GameObject("Impulso visual del ataque").transform;
        attackVisualPivot.SetParent(transform, false);
        attackVisualPivot.SetSiblingIndex(order);
        visual.SetParent(attackVisualPivot, false);
    }

    // Local position (meters) and Euler angle accent, then exact return to the authored pose.
    public static void AttackAccentAt(float elapsed, out Vector3 position, out Vector3 euler) {
        position = Vector3.zero;
        euler = Vector3.zero;
        if (elapsed <= 0f || elapsed >= AttackAccentDuration) return;
        var windup = new Vector3(-.035f,-.050f,-.10f);
        var hit = new Vector3(.055f,-.105f,.30f);
        var recoil = new Vector3(.024f,-.046f,.13f);
        var windupAngles = new Vector3(-9f,-3f,-5f);
        var hitAngles = new Vector3(12f,4f,4f);
        var recoilAngles = new Vector3(5f,1f,-2f);
        if (elapsed < .115f) {
            float t = Mathf.SmoothStep(0f,1f,elapsed/.115f);
            position = windup*t;
            euler = windupAngles*t;
        } else if (elapsed < .245f) {
            float t = (elapsed-.115f)/.130f;
            t = 1f - Mathf.Pow(1f-t, 2f);
            position = Vector3.Lerp(windup, hit, t);
            euler = Vector3.Lerp(windupAngles, hitAngles, t);
        } else if (elapsed < .365f) {
            float t = Mathf.SmoothStep(0f,1f,(elapsed-.245f)/.12f);
            position = Vector3.Lerp(hit, recoil, t);
            euler = Vector3.Lerp(hitAngles, recoilAngles, t);
        } else {
            float t = 1f-Mathf.SmoothStep(0f,1f,(elapsed-.365f)/(AttackAccentDuration-.365f));
            position = recoil*t;
            euler = recoilAngles*t;
        }
    }

    void PlayAttackAccent() {
        if (!attackVisualPivot) return;
        attackVisualStart = Time.time;
        var center = transform.TransformPoint(body.center);
        float size = Mathf.Max(.1f, Mathf.Abs(transform.lossyScale.z));
        attackClearance = .30f;
        int count = Physics.SphereCastNonAlloc(center, .10f * size, transform.forward, attackClearanceHits,
            (.30f + body.radius) * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i=0; i<count; i++) {
            var hit = attackClearanceHits[i];
            if (!hit.collider || hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<FirstPersonController>() ||
                hit.collider.GetComponentInParent<CreatureBrain>()) continue;
            attackClearance = Mathf.Min(attackClearance, Mathf.Max(0f, hit.distance / size - body.radius));
        }
        if (count == attackClearanceHits.Length) attackClearance = 0f;
    }

    void LateUpdate() {
        if (!attackVisualPivot || attackVisualStart < 0f) return;
        float elapsed = Time.time - attackVisualStart;
        if (elapsed >= AttackAccentDuration) { ResetAttackAccent(); return; }
        AttackAccentAt(elapsed,out var position,out var euler);
        position.z = Mathf.Min(position.z,attackClearance);
        attackVisualPivot.localPosition = position;
        attackVisualPivot.localRotation = Quaternion.Euler(euler);
    }

    void ResetAttackAccent() {
        attackVisualStart = -1f;
        if (!attackVisualPivot) return;
        attackVisualPivot.localPosition = Vector3.zero;
        attackVisualPivot.localRotation = Quaternion.identity;
    }

    void Awake() {
        body = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        SetUpAttackVisual();
        voice = gameObject.AddComponent<AudioSource>();
        steps = gameObject.AddComponent<AudioSource>();
        foreach (var s in new[] { voice, steps }) {
            s.spatialBlend = 1;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2;
            s.maxDistance = 26;
            s.playOnAwake = false;
        }
        voice.loop = true;
        voice.clip = breathClip;
    }

    void OnEnable() => Noise.Heard += OnNoise;
    void OnDisable() { Noise.Heard -= OnNoise; ResetAttackAccent(); }

    void Start() {
        grid = CellGrid.Instance;
        Harmless |= ChapterManager.TestMode;
        var player = FirstPersonController.Current;
        if (player != null) Physics.IgnoreCollision(body, player.GetComponent<CharacterController>());
        if (startDormant) SetDormant(true);
        else { if (voice.clip != null) voice.Play(); PickPatrol(); }
    }

    public void SetDormant(bool dormant) {
        State = dormant ? CreatureState.Dormant : CreatureState.Patrol;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = !dormant;
        body.enabled = !dormant;
        if (dormant) {
            ResetAttackAccent();
            voice.Stop();
            if (warnVoice) warnVoice.Stop();
        }
        else { if (voice.clip != null && !voice.isPlaying) voice.Play(); PickPatrol(); }
    }

    // Aparece en un punto y persigue un lugar concreto (para las escenas preparadas del guion).
    public void Ambush(Vector3 from, Vector3 toward) {
        if (State == CreatureState.Dormant) SetDormant(false);
        Teleport(from);
        graceUntil = Time.time + 1;
        StartChase(toward);
    }

    public void Teleport(Vector3 position) {
        body.enabled = false;
        transform.position = position;
        body.enabled = true;
        path.Clear();
    }

    // El antidoto lo quema: "seconds" retorciendose y en el suelo, y otros tantos levantandose.
    // Durante todo ese tiempo no oye ni puede atrapar.
    public void Stun(float seconds) {
        State = CreatureState.Stunned;
        stunUntil = Time.time + seconds;
        recoverUntil = stunUntil;
        path.Clear();
        if (animator != null) animator.SetBool("Stunned", true);
        Burn(seconds);
    }

    float recoverUntil, distractedUntil;
    static AudioClip hiss, investigationStep;
    static Material smoke;

    // Siseo de quemadura, humo que sale del cuerpo y un brillo verde mientras se quema.
    void Burn(float seconds) {
        if (hiss == null) hiss = Resources.Load<AudioClip>("Audio/Next/AntidoteHiss") ?? Sounds.Noise("Quemadura", 1.6f, .35f);
        voice.PlayOneShot(hiss, 1);
        if (smoke == null) {
            smoke = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            smoke.SetFloat("_Surface", 1);
            smoke.SetColor("_BaseColor", new Color(.75f, .85f, .75f, .35f));
            smoke.renderQueue = 3000;
            smoke.SetOverrideTag("RenderType", "Transparent");
            smoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            smoke.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            smoke.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            smoke.SetInt("_ZWrite", 0);
        }
        var g = new GameObject("Quemadura");
        g.transform.SetParent(transform, false);
        g.transform.localPosition = Vector3.up * 1.2f;
        var ps = g.AddComponent<ParticleSystem>();
        ps.Stop();
        var main = ps.main;
        main.duration = seconds;
        main.loop = false;
        main.startLifetime = 1.6f;
        main.startSpeed = 1.2f;
        main.startSize = new ParticleSystem.MinMaxCurve(.25f, .6f);
        main.startColor = new Color(.7f, .9f, .7f, .45f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        var emission = ps.emission;
        emission.rateOverTime = 28;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(.8f, 1.6f, .6f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 2));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                     new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(0, 1) });
        color.color = fade;
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial = smoke;
        ps.Play();
        var glow = g.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(.4f, 1, .45f);
        glow.range = 4;
        glow.intensity = 2.5f;
        glow.shadows = LightShadows.None;
        Destroy(glow, seconds);
        Destroy(g, seconds + 2);
    }

    // Control directo desde una secuencia: camina hacia un punto, sin escuchar.
    public void Script(Vector3 destination) {
        if (State == CreatureState.Dormant) SetDormant(false);
        State = CreatureState.Scripted;
        target = destination;
        path.Clear();
    }

    public void Release(CreatureState next = CreatureState.Patrol) {
        State = next;
        graceUntil = Time.time + 4;
        if (next == CreatureState.Patrol) PickPatrol();
    }

    public void PlayAttack() {
        PlayAttackAccent();
        if (animator != null) animator.SetTrigger("Attack");
        if (attackClip != null) voice.PlayOneShot(attackClip, 1);
    }

    // Audio del encuentro, independiente del sistema de ruido que escucha la criatura.
    public void PlayRevealSound() {
        PlayEncounterSound(.93f);
    }

    void PlayEncounterSound(float volume) {
        if (!warning) warning = Resources.Load<AudioClip>("Creature/MonstruoAparicion");
        if (!warning) return;
        if (!warnVoice) {
            warnVoice = gameObject.AddComponent<AudioSource>();
            warnVoice.playOnAwake = false;
            warnVoice.spatialBlend = 1;
            warnVoice.dopplerLevel = 0;
            warnVoice.rolloffMode = AudioRolloffMode.Linear;
            warnVoice.minDistance = 3;
            warnVoice.maxDistance = 22;
        }
        warnVoice.PlayOneShot(warning, volume);
    }

    void OnNoise(Vector3 position, float radius) {
        if (State is CreatureState.Dormant or CreatureState.Stunned or CreatureState.Scripted) return;
        float distance = Vector3.Distance(Flat(position), Flat(transform.position));
        if (distance > radius) return;
        LastHeardAt = Time.time;
        // Piedra lanzada: si no esta persiguiendo, se gira de golpe hacia el ruido y va a olfatear alli.
        if (Noise.Distraction) {
            distractedUntil = Time.time + 2.8f;
            // (el cuerpo gira solo al caminar hacia alli; el sobresalto de la cabeza lo da la animacion de alerta)
            if (animator != null) animator.SetTrigger("Alert");
            Investigate(position);
            StoryEvents.Raise("piedra-distrajo");
            return;
        }
        if (Time.time < distractedUntil && State == CreatureState.Investigate) return;
        if (distance < chaseHearing && radius >= 5 || State == CreatureState.Chase) StartChase(position);
        else Investigate(position);
    }

    void StartChase(Vector3 position) {
        if (State != CreatureState.Chase) {
            if (animator != null) animator.SetTrigger("Alert");
            if (alertClip != null) voice.PlayOneShot(alertClip, .9f);
        }
        State = CreatureState.Chase;
        LastHeardAt = Time.time;
        RouteTo(position);
    }

    void Investigate(Vector3 position) {
        State = CreatureState.Investigate;
        listenUntil = 0;
        RouteTo(position);
    }

    void PickPatrol() {
        if (grid == null) return;
        var cells = patrolArea.Length > 0 ? new List<Vector2Int>(patrolArea) : grid.OpenCells(true);
        if (cells.Count == 0) return;
        RouteTo(grid.Center(cells[Random.Range(0, cells.Count)]));
    }

    void RouteTo(Vector3 position) {
        target = position;
        path.Clear();
        if (grid == null) return;
        var to = grid.ToCell(position);
        if (!grid.Walkable(to, true)) return;
        path.AddRange(grid.Path(grid.ToCell(transform.position), to, true));
    }

    void Update() {
        if (State == CreatureState.Dormant) return;
        var hunted = FirstPersonController.Current;
        if (Hunting && hunted != null && Time.time > huntRefresh && Time.time >= distractedUntil && State is CreatureState.Patrol or CreatureState.Investigate or CreatureState.Chase) {
            huntRefresh = Time.time + .4f;
            if (State != CreatureState.Chase) StartChase(hunted.transform.position);
            else { LastHeardAt = Time.time; RouteTo(hunted.transform.position); }
        }
        float speed = 0;
        switch (State) {
            case CreatureState.Stunned:
                // Primero en el suelo quemandose; despues la animacion de levantarse (Recover) y por fin vuelve a patrullar.
                if (Time.time >= stunUntil - .6f && animator != null && animator.GetBool("Stunned")) animator.SetBool("Stunned", false);
                if (Time.time >= recoverUntil) Release(CreatureState.Patrol);
                break;
            case CreatureState.Scripted:
                speed = chaseSpeed;
                MoveToward(target, speed);
                break;
            case CreatureState.Chase:
                speed = chaseSpeed;
                if (Time.time - LastHeardAt > giveUpSeconds) Investigate(target);
                else if (!FollowPath(speed) && Flat(transform.position - target).magnitude > .6f) MoveToward(target, speed);
                break;
            case CreatureState.Investigate:
                if (FollowPath(investigateSpeed)) speed = investigateSpeed;
                else {
                    if (listenUntil == 0) listenUntil = Time.time + listenSeconds;
                    if (Time.time >= listenUntil) { State = CreatureState.Patrol; PickPatrol(); }
                }
                break;
            default:
                if (FollowPath(patrolSpeed)) speed = patrolSpeed;
                else PickPatrol();
                break;
        }
        if (animator != null) {
            animator.SetFloat("Speed", speed <= .05f ? 0 : speed < 2 ? 1 : 2, .15f, Time.deltaTime);
            animator.SetBool("Investigate", State == CreatureState.Investigate && speed <= .05f);
        }
        if (speed > .05f) {
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0) {
                if (!investigationStep && State == CreatureState.Investigate)
                    investigationStep = Resources.Load<AudioClip>("Audio/Next/CreatureDistractedStep");
                var cue = State == CreatureState.Investigate && investigationStep ? investigationStep : stepClip;
                if (cue) steps.PlayOneShot(cue, speed > 3 ? .8f : .45f);
                stepTimer = speed > 3 ? .33f : .6f;
            }
        }
        CheckCatch();
    }

    bool FollowPath(float speed) {
        while (path.Count > 0 && Flat(grid.Center(path[0]) - transform.position).magnitude < .4f) path.RemoveAt(0);
        if (path.Count == 0) return false;
        MoveToward(grid.Center(path[0]), speed);
        return true;
    }

    void MoveToward(Vector3 point, float speed) {
        var to = Flat(point - transform.position);
        if (to.magnitude < .05f) return;
        var dir = to.normalized;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 300 * Time.deltaTime);
        body.Move(dir * Mathf.Min(speed * Time.deltaTime, to.magnitude) + Vector3.down * 2 * Time.deltaTime);
    }

    void CheckCatch() {
        var player = FirstPersonController.Current;
        if (player == null || Harmless || player.Hidden || Time.time < graceUntil) return;
        if (State is CreatureState.Stunned or CreatureState.Scripted or CreatureState.Dormant) return;
        if (Flat(player.transform.position - transform.position).magnitude > catchDistance) return;
        // En un conducto o escondite donde la criatura no cabe, no puede alcanzarlo.
        if (grid != null && !grid.Walkable(grid.ToCell(player.transform.position), true)) return;
        var manager = ChapterManager.Instance;
        if (manager == null || manager.Busy) return;
        // Lo agarra, lo levanta, el jugador ve la boca y se lo come (ver DeathSequence).
        DeathSequence.Play(this, player);
    }

    static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
}
}
