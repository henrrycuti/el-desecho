using System;
using UnityEngine;

namespace ElDesecho {
public sealed class FlatFootstepsAudio : MonoBehaviour {
    public enum Surface { None, Dry, Wet }
    public const string ResourcePath = "Audio/PasosSueloFirme";
    public const string WaterResourcePath = "Audio/PasosAgua";
    AudioSource dry, wet, active;
    bool dryStarted, wetStarted;

    public AudioSource Configure() => dry ? dry : (dry=MakeSource(ResourcePath));
    public AudioSource ConfigureWater() => wet ? wet : (wet=MakeSource(WaterResourcePath));

    AudioSource MakeSource(string path) {
        var clip=Resources.Load<AudioClip>(path);
        if(!clip) return null;
        var output=gameObject.AddComponent<AudioSource>();
        output.clip=clip;
        output.playOnAwake=false;
        output.loop=true;
        output.spatialBlend=0;
        output.volume=0;
        output.priority=120;
        return output;
    }

    public static float Cadence(bool running,bool crouch) => crouch ? .78f : running ? 1.52f : 1f;
    public static float WaterVolume(bool running,bool crouch) => crouch ? .14f : running ? .52f : .26f;
    public static bool IsFlatFloor(Collider floor,Vector3 normal) => Classify(floor,normal,false)==Surface.Dry;

    public static Surface Classify(Collider floor,Vector3 normal,bool flooded) {
        if(!floor || normal.y<.92f) return Surface.None;
        var name=floor.name;
        foreach(var blocked in excluded)
            if(name.StartsWith(blocked,StringComparison.OrdinalIgnoreCase)) return Surface.None;
        var cell=floor.transform.parent;
        bool wetCell=cell && !cell.Find("Suelo seco") && (cell.Find("Agua") || cell.Find("Agua profunda"));
        return flooded || wetCell || name.StartsWith("Agua",StringComparison.OrdinalIgnoreCase) ? Surface.Wet : Surface.Dry;
    }

    public static Surface AtFeet(CharacterController body,bool flooded) {
        if(!body.isGrounded) return Surface.None;
        var origin=body.transform.position+Vector3.up*.30f;
        if(!Physics.Raycast(origin,Vector3.down,out var hit,.65f,~0,QueryTriggerInteraction.Ignore) || hit.collider==body)
            return Surface.None;
        return Classify(hit.collider,hit.normal,flooded);
    }

    static readonly string[] excluded={"Pelda","Escalera","Pasarela","Rejilla","Tuber"};

    public void Tick(Surface surface, bool moving,bool running,bool crouch) {
        AudioSource target=null;
        if(moving && surface==Surface.Dry) target=Configure();
        else if(moving && surface==Surface.Wet) target=ConfigureWater();
        if(active && active!=target) { active.Pause(); active.volume=0; active=null; }
        if(!target) return;

        bool water=surface==Surface.Wet;
        float rate=water ? (crouch?.79f:running?1.28f:1f) : Cadence(running,crouch);
        if(active!=target) {
            target.pitch=rate;
            if(water ? wetStarted : dryStarted) target.UnPause();
            else {
                target.Play();
                if(water) wetStarted=true;
                else dryStarted=true;
            }
            active=target;
        }
        target.pitch=Mathf.MoveTowards(target.pitch,rate,Time.deltaTime*5f);
        float volume=water?WaterVolume(running,crouch):crouch?.115f:running?.33f:.24f;
        target.volume=Mathf.MoveTowards(target.volume,volume,Time.deltaTime*4.5f);
    }

    void OnDisable() {
        if(dry) dry.Stop();
        if(wet) wet.Stop();
        active=null; dryStarted=wetStarted=false;
    }
}
}
