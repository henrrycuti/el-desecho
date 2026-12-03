using System.Collections;
using UnityEngine;

namespace ElDesecho {
// Capitulo 1: la alarma y el ataque. La criatura irrumpe, aplasta el GPS, el periodista cae y pierde la linterna,
// el cientifico la frena con una barra y la puerta de entrada se cierra: no hay vuelta atras.
public sealed class Chapter1Sequence : MonoBehaviour {
    public CreatureBrain creature;
    public Transform scientist, vent, entranceDoor, droppedFlashlight;
    public AlarmLights alarm;
    public int firstStepAfterAttack = 5;

    public const string ScientistGreeting = "Oye… no te vayas.";
    public const string ScientistDirections = "Necesito que me ayudes. El antídoto… no está en el laberinto. Busca la sala de pantallas. Al fondo hay un compartimiento. Dejé el frasco azul ahí.";
    public const string ScientistRequest = "Si lo encuentras… tráelo.";
    public const string ScientistExperiment = "Trabajábamos en un compuesto para eliminar residuos peligrosos. En una prueba reaccionó: se volvió una masa viva.";
    public const string ScientistContainment = "Después se dividió. Intentamos contenerla, pero el laboratorio cayó en el caos.";
    public const string ScientistArchive = "Toma el archivo con los registros. Llévalo a las autoridades.";
    ScientistDialogueVoice scientistVoice;
    WoundedScientistGesture gesture;
    bool scientistCried;

    void OnEnable() {
        ConfigureScientistDialogue();
        StoryEvents.Raised += OnEvent;
    }

    public bool ConfigureScientistDialogue() {
        var narrative=transform.parent ? transform.parent.GetComponentInChildren<ObjectiveManager>(true) : null;
        if (!narrative) return false;
        // Identify the original encounter and its archive step by events, not by absolute index.
        int i=narrative.steps.FindIndex(s=>s.completeOn=="cientifico");
        if(i<0 || i+1>=narrative.steps.Count) return false;
        var dialogue=narrative.steps[i+1];
        if(!dialogue.dialogue || dialogue.raiseOnStart!="archivo") return false;
        dialogue.lines=new[]{
            ScientistGreeting,
            ScientistDirections,
            ScientistRequest,
            ScientistExperiment,
            ScientistContainment,
            ScientistArchive
        };
        return true;
    }

    public WoundedScientistGesture PrepareScientistVisual() {
        if (!scientist || !gameObject.scene.isLoaded) return null;
        if (!gesture) gesture=WoundedScientistGesture.Attach(WoundedScientistVisual.Install(gameObject.scene));
        return gesture;
    }
    void OnDisable() {
        StoryEvents.Raised -= OnEvent;
        if (scientistVoice) scientistVoice.StopVoice();
    }

    void Start() {
        // Al volver a un punto de control despues del ataque, el laboratorio ya esta en alarma.
        var manager = ChapterManager.Instance;
        int step = manager != null ? manager.PendingStep : 0;
        if (step >= firstStepAfterAttack) AfterAttack();
        else if (creature != null) creature.SetDormant(true);
        if (scientist != null && step < firstStepAfterAttack) scientist.gameObject.SetActive(step >= 2);
        if (Application.isPlaying) {
            PrepareScientistVisual();
            if (scientist && !scientist.TryGetComponent<ScientistDialogueVoice>(out scientistVoice))
                scientistVoice=scientist.gameObject.AddComponent<ScientistDialogueVoice>();
        }
    }

    void OnEvent(string id) {
        if (id == "alarma") {
            if (gesture) gesture.EndRequest();
            if (scientistVoice) scientistVoice.StopVoice();
            StartCoroutine(Attack());
        }
        if (id == "cientifico" && Application.isPlaying) PrepareScientistVisual()?.RequestHelp();
        if (id == "cientifico-aparece" && scientist != null) {
            scientist.gameObject.SetActive(true);
            PlayScientistCry();
        }
        if (id == "archivo") Equipment.File = true;
    }

    void PlayScientistCry() {
        if (scientistCried || !scientist) return;
        var clip = Resources.Load<AudioClip>("Audio/Voices/Scientist/Cry");
        if (!clip) return;
        scientistCried = true;
        var source = scientist.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 4.5f;
        source.maxDistance = 44f;
        source.dopplerLevel = 0f;
        source.volume = .83f;
        source.clip = clip;
        source.Play();
    }

    void AfterAttack() {
        if (alarm != null) alarm.Activate();
        if (scientist != null) scientist.gameObject.SetActive(false);
        CloseDoor();
        if (creature != null) {
            creature.startDormant = false;
            creature.SetDormant(false);
        }
    }

    void CloseDoor() {
        if (entranceDoor != null) entranceDoor.localRotation = Quaternion.identity;
    }

    IEnumerator Attack() {
        var player = FirstPersonController.Current;
        var say = ObjectiveManager.Instance;
        player.InputLocked = true;
        alarm.Activate();
        say.Say("Todo se tiñó de rojo. La alarma me retumba en los oídos.");
        yield return new WaitForSeconds(2.2f);

        creature.Teleport(vent.position);
        creature.SetDormant(false);
        creature.PlayRevealSound();
        say.Say("Acabo de ver algo salir del conducto. ¿Qué es eso?");
        float until = Time.time + 6;
        while (Time.time < until) {
            var toPlayer = player.transform.position - creature.transform.position;
            toPlayer.y = 0;
            if (toPlayer.magnitude < 2) break;
            creature.Script(player.transform.position - toPlayer.normalized * 1.6f);
            player.LookAt(creature.transform.position + Vector3.up * 1.8f);
            yield return null;
        }
        player.LookAt(creature.transform.position + Vector3.up * 1.8f);
        creature.PlayAttack();
        player.Shake(1);
        Equipment.LoseGps(); player.GpsDevice?.StowForInteraction();
        say.Say("Me golpeó. No puedo ponerme de pie.");
        yield return new WaitForSeconds(1.6f);

        Equipment.Flashlight = false;
        player.SetFlashlight(false);
        player.Shake(.8f);
        if (droppedFlashlight != null) {
            droppedFlashlight.gameObject.SetActive(true);
            droppedFlashlight.position = player.transform.position + player.transform.forward * .6f + Vector3.up * .3f;
            var rb = droppedFlashlight.GetComponent<Rigidbody>();
            if (rb != null) rb.linearVelocity = -player.transform.right * 3 + Vector3.up;
        }
        say.Say("Se me cayó la linterna. La oí rodar, pero no la veo.");
        yield return new WaitForSeconds(1.6f);

        if (scientist != null) scientist.position = creature.transform.position - creature.transform.right * 1.1f;
        creature.Stun(5);
        say.Say("Vi al científico clavarle una barra de metal. Me gritó que corriera.");
        yield return new WaitForSeconds(1.2f);
        CloseDoor();
        player.Shake(.5f);
        say.Say("La puerta por la que entré se cerró de golpe. Ya no puedo volver.");
        yield return new WaitForSeconds(.8f);
        if (scientist != null) scientist.gameObject.SetActive(false);
        player.InputLocked = false;
        StoryEvents.Raise("ataque-fin");
    }
}
}
