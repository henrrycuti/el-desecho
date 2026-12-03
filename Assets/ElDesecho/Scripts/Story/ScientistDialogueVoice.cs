using UnityEngine;
using System;

namespace ElDesecho {
[DisallowMultipleComponent]
public sealed class ScientistDialogueVoice : MonoBehaviour {
    public const string Root="Audio/Voices/Scientist/";
    static readonly string[] Lines={
        Chapter1Sequence.ScientistGreeting,Chapter1Sequence.ScientistDirections,Chapter1Sequence.ScientistRequest,
        Chapter1Sequence.ScientistExperiment,Chapter1Sequence.ScientistContainment,Chapter1Sequence.ScientistArchive
    };
    readonly AudioClip[] clips=new AudioClip[6];
    readonly bool[] attempted=new bool[6];
    AudioSource voice;
    int playing=-1;
    public AudioClip CurrentClip=>voice?voice.clip:null;
    public int CurrentLine=>playing;

    void LateUpdate() => Synchronize(ObjectiveManager.Instance);

    public static string ResourceForLine(string subtitle) {
        int i=Array.IndexOf(Lines,subtitle);
        return i>=0 ? Root+(i+1).ToString("00",System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    public void Synchronize(ObjectiveManager manager,Func<string,AudioClip> loader=null) {
        int i=manager && manager.gameObject.scene==gameObject.scene && manager.InDialogue &&
            manager.Current?.raiseOnStart=="archivo" ? Array.IndexOf(Lines,manager.Subtitle) : -1;
        if(i<0) { StopVoice();return; }
        if(playing==i)return;
        StopVoice();
        playing=i;
        if(!attempted[i]) {
            attempted[i]=true;
            var address=ResourceForLine(Lines[i]);
            clips[i]=loader==null?Resources.Load<AudioClip>(address):loader(address);
        }
        if(!clips[i])return; // The authored subtitles continue normally when no clip is present.
        if(!voice) {
            voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.spatialBlend=.58f;
            voice.minDistance=1.25f;
            voice.maxDistance=7;
            voice.rolloffMode=AudioRolloffMode.Linear;
            voice.loop=false;
        }
        voice.clip=clips[i];
        if(Application.isPlaying)voice.Play();
    }

    public void StopVoice() {
        playing=-1;
        if(!voice)return;
        if(Application.isPlaying)voice.Stop();
        voice.clip=null;
    }
    void OnDisable()=>StopVoice();
}
}
