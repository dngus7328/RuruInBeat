using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Presentation-only cues. Never owns chart timing, music or judgement.
[DisallowMultipleComponent]
public sealed class RuruSfx : MonoBehaviour
{
    public enum Cue { Click, DialogueNext, DialogueType, Unlock, ErrorDiscovery,
        MonitorOpen, MonitorClose, Countdown, Go, Hit, Laser, Barrage, Bomb }
    private struct Spec
    {
        public float start,end,gain,gap;
        public bool combat;
        public Spec(float start,float end,float gain,float gap,bool combat=false)
        {this.start=start;this.end=end;this.gain=gain;this.gap=gap;this.combat=combat;}
    }
    // Measured source intervals, seconds. Original MP3s remain byte-identical.
    private static readonly Spec[] Specs={
        new Spec(.092f,.19f,.33f,.045f),
        new Spec(.050f,.16f,.27f,.060f),
        new Spec(.055f,.098f,.35f,.045f),
        new Spec(.012f,.76f,.36f,.30f),
        new Spec(.010f,.85f,.32f,.30f),
        new Spec(.29f,1.19f,.40f,.15f),
        new Spec(.090f,.35f,.34f,.15f),
        new Spec(.19f,.39f,.32f,.12f),
        new Spec(.012f,.55f,.38f,.15f),
        new Spec(.070f,.31f,.34f,.10f,true),
        new Spec(.012f,1.40f,.85f,.12f,true),
        new Spec(.035f,.34f,.95f,.085f,true),
        new Spec(0f,1.12f,.65f,0f,true)
    };
    private static RuruSfx instance;
    private static bool unlockPending;
    private MonoBehaviour errorOwner;
    private AudioSource[] voices;
    private AudioClip[] playable;
    private AudioClip[] accentClips;
    private float[] last;
    private int lastBombFrame=-1;
    private float nextButtonDiscovery,nextPointerSync;
    private readonly HashSet<Button> bound=new HashSet<Button>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic(){instance=null;unlockPending=false;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if(instance!=null||!Application.isPlaying)return;
        var host=new GameObject("RuruSfx_Runtime");
        DontDestroyOnLoad(host);
        instance=host.AddComponent<RuruSfx>();
        instance.Prepare();
        SceneManager.sceneLoaded+=instance.OnSceneLoaded;
    }
    public static float MixGain(float master,float sfx,float cueGain)
        => Mathf.Clamp01(master)*Mathf.Clamp01(sfx)*Mathf.Clamp01(cueGain);
    private static float CurrentGain(float cueGain)
    {
        var save=SaveManager.Instance;
        return save!=null&&save.Data!=null
            ? MixGain(save.Data.masterVolume,save.Data.sfxVolume,cueGain)
            : Mathf.Clamp01(cueGain);
    }
    private void Prepare()
    {
        voices=new AudioSource[Specs.Length];playable=new AudioClip[Specs.Length];
        last=new float[Specs.Length];
        accentClips=new AudioClip[Specs.Length];
        for(int i=0;i<Specs.Length;i++)
        {
            last[i]=-1000f;
            var raw=Resources.Load<AudioClip>("RuruSfx/"+((Cue)i).ToString());
            if(raw==null)continue;
            playable[i]=Trim(raw,Specs[i],(Cue)i);
            if(playable[i]==null)continue;
            float accentLength = (Cue)i switch
            {
                Cue.Barrage => .095f,
                Cue.Bomb => .16f,
                Cue.Laser => .22f,
                _ => 0f
            };
            if (accentLength > 0f)
                accentClips[i] = Trim(raw, Specs[i], (Cue)i, accentLength);
            var voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.loop=false;voice.spatialBlend=0f;
            voice.ignoreListenerPause=!Specs[i].combat;
            voice.priority=VoicePriority((Cue)i);
            voice.clip=playable[i];voices[i]=voice;
        }
    }
    public static int VoicePriority(Cue cue)
    {
        // Dedicated attack transients must remain audible in the music mix.
        return cue==Cue.Bomb?70:(cue==Cue.Barrage||cue==Cue.Laser)?80:Specs[(int)cue].combat?160:100;
    }
    public static float PeakLimit(Cue cue)=>(cue==Cue.Barrage||cue==Cue.Laser)?.85f:.70f;
    public static float NormalizationGain(Cue cue,float peak)
    {
        if(peak<=.00001f)return 1f;
        return Mathf.Min(cue==Cue.Barrage?4f:2.5f,PeakLimit(cue)/peak);
    }

    public static float EmphasizeAttack(Cue cue,float sample,float elapsed)
    {
        if((cue!=Cue.Barrage&&cue!=Cue.Laser)||elapsed>=.070f)return sample;
        // Lift quieter samples at the leading edge, tapering back to the
        // original tail and leaving full-scale peaks at the existing ceiling.
        float emphasis=.75f*Mathf.SmoothStep(1f,0f,Mathf.InverseLerp(.024f,.070f,elapsed));
        float headroom=Mathf.Clamp01(1f-Mathf.Abs(sample)/PeakLimit(cue));
        return sample*(1f+emphasis*headroom);
    }
    // Locate the first substantial attack in the early combat waveform.
    // Five-millisecond RMS blocks suppress encoder noise; search only the
    // first 300 ms, rather than trimming to a later tail peak.
    public static int BombAttackFrame(float[] pcm,int channels,int rate)
    {
        if(pcm==null||channels<=0||rate<=0)return 0;
        int window=Mathf.Max(1,Mathf.RoundToInt(rate*.005f));
        int limit=Mathf.Min(pcm.Length/channels,Mathf.RoundToInt(rate*.30f));
        if(limit<window)return 0;
        int blocks=limit/window;
        float[] energy=new float[blocks];
        float max=0f;
        for(int b=0;b<blocks;b++)
        {
            double sum=0d;
            int first=b*window*channels;
            for(int j=0;j<window*channels;j++)
            {
                float sample=pcm[first+j];
                sum+=(double)sample*sample;
            }
            energy[b]=Mathf.Sqrt((float)(sum/(window*channels)));
            max=Mathf.Max(max,energy[b]);
        }
        if(max<.0001f)return 0;
        // Preserve the attack itself, with 1ms of lead for a clean edge.
        for(int b=0;b<blocks;b++)
            if(energy[b]>=max*.15f)
                return Mathf.Max(0,b*window-Mathf.RoundToInt(rate*.001f));
        return 0;
    }
    private static AudioClip Trim(AudioClip raw,Spec spec,Cue cue,float maxSeconds = 0f)
    {
        if(raw.samples<=0||raw.channels<=0)return null;
        if(raw.loadState==AudioDataLoadState.Unloaded)raw.LoadAudioData();
        int first=Mathf.Clamp(Mathf.RoundToInt(spec.start*raw.frequency),0,raw.samples-1);
        int end=Mathf.Clamp(Mathf.RoundToInt(spec.end*raw.frequency),first+1,raw.samples);
        int frames=end-first,channels=raw.channels;
        var pcm=new float[frames*channels];
        if(!raw.GetData(pcm,first))return null;
        if(cue==Cue.Bomb||cue==Cue.Barrage||cue==Cue.Laser)
        {
            int attack=BombAttackFrame(pcm,channels,raw.frequency);
            if(attack>0&&attack<frames)
            {
                float[] aligned=new float[(frames-attack)*channels];
                Array.Copy(pcm,attack*channels,aligned,0,aligned.Length);
                pcm=aligned;
                frames-=attack;
            }
        }
        if (maxSeconds > 0f)
            frames = Mathf.Min(frames, Mathf.Max(1, Mathf.RoundToInt(maxSeconds * raw.frequency)));
        float peak=0f;
        for (int i = 0; i < frames * channels; i++)
            peak = Mathf.Max(peak, Mathf.Abs(pcm[i]));
        float gain=NormalizationGain(cue,peak);
        int fadeIn=Mathf.Max(1,Mathf.RoundToInt(raw.frequency*.002f));
        int fadeOut=Mathf.Max(1,Mathf.RoundToInt(raw.frequency*Mathf.Min(.025f,frames/(float)raw.frequency*.2f)));
        for(int n=0;n<frames;n++)
        {
            float envelope=Mathf.Min(1f,Mathf.Min(n/(float)fadeIn,(frames-1-n)/(float)fadeOut));
            for(int ch=0;ch<channels;ch++)
            {
                int index=n*channels+ch;
                pcm[index]=EmphasizeAttack(cue,pcm[index]*gain,n/(float)raw.frequency)*envelope;
            }
        }
        var clip=AudioClip.Create(raw.name+"_GameCue",frames,channels,raw.frequency,false);
        if (pcm.Length != frames * channels) Array.Resize(ref pcm, frames * channels);
        if(!clip.SetData(pcm,0)){Destroy(clip);return null;}
        return clip;
    }
    // True even at mute/throttle if replacement exists: never layer the old hit.
    public static bool Play(Cue cue)
    {
        if(instance==null)Install();
        if(instance==null||instance.voices==null)return false;
        int i=(int)cue;
        if(i<0||i>=Specs.Length||instance.voices[i]==null)return false;
        var spec=Specs[i];
        if(!Application.isFocused||spec.combat&&AudioListener.pause)return true;
        float now=Time.unscaledTime;
        if(cue==Cue.Bomb)
        {
            // Each detonation owns its event. Coincident blasts share one
            // transient, but separate frames cannot lose sound to a cooldown.
            if(instance.lastBombFrame==Time.frameCount)return true;
            instance.lastBombFrame=Time.frameCount;
        }
        else if(now-instance.last[i]<spec.gap)return true;
        instance.last[i]=now;
        var voice=instance.voices[i];
        voice.volume=CurrentGain(spec.gain);
        voice.Stop();
        if(voice.volume>0f)voice.Play();
        return true;
    }

    // Combat cues use their own voices so a new volley cannot cut off a
    // detonation or a laser that is already playing.
    public static double ScheduleChartCue(AudioSource voice,Cue cue,double dspTime,float accent = 0f)
    {
        if(instance==null)Install();
        if(instance==null||instance.playable==null)return dspTime;
        int index = (int)cue;
        AudioClip accentedClip = instance.accentClips[index];
        bool useAccent = accent > 0f && accentedClip != null;
        var clip = useAccent ? accentedClip : instance.playable[index];
        float gain = CurrentGain(Specs[index].gain * (useAccent ? Mathf.Clamp01(accent) : 1f));
        if(clip==null||gain<=0f)return dspTime;
        voice.clip=clip;
        voice.priority=VoicePriority(cue);
        voice.volume=gain;
        voice.PlayScheduled(dspTime);
        return dspTime+(double)clip.samples/clip.frequency;
    }
    public static bool TryGetCountdownCue(string label,out Cue cue)
    {
        if(label=="GO!"||label=="GO")
        {
            cue=Cue.Go;
            return true;
        }
        cue=Cue.Countdown;
        // READY is a visual preparation stage, not an extra numeric beat.
        return label=="3"||label=="2"||label=="1";
    }
    public static void Countdown(string label)
    {
        if(TryGetCountdownCue(label,out Cue cue))Play(cue);
    }
    public static void TypeCharacters(TMP_Text text,int previous,int current)
    {
        if(text==null||current<=previous)return;
        var info=text.textInfo;
        for(int i=Mathf.Max(0,previous);i<Mathf.Min(current,info.characterCount);i++)
        {
            char c=info.characterInfo[i].character;
            if(!char.IsWhiteSpace(c)&&!char.IsPunctuation(c)&&!char.IsControl(c))
            {Play(Cue.DialogueType);return;}
        }
    }
    public static bool IsErrorLine(StoryLine line,bool continuing)
    {
        // Match the original authored text, independently of display language.
        if(line==null||line.sound!=null)return false;
        return (line.speaker=="피노"&&
            (line.text=="이건… 바이러스 반응?!"||
             (continuing&&line.text=="큰일 나기 전에 처리해야겠어!")))||
            line.text=="점검 중인 피노의 옆에서 새로운 이상 신호가 튀어나왔다.";
    }
    public static void ErrorLine(StoryLine line,MonoBehaviour owner)
    {
        if(instance==null)Install();
        if(instance==null||owner==null)return;
        bool continuing=instance.errorOwner==owner;
        if(!IsErrorLine(line,continuing))
        {
            StopErrorLine(owner);
            return;
        }
        instance.errorOwner=owner;
        instance.RefreshErrorLoop();
    }
    public static void StopErrorLine(MonoBehaviour owner)
    {
        if(instance==null||instance.errorOwner!=owner)return;
        instance.ClearErrorLoop();
    }
    private void ClearErrorLoop()
    {
        errorOwner=null;
        var voice=voices?[(int)Cue.ErrorDiscovery];
        if(voice==null)return;
        voice.Stop();
        voice.loop=false;
    }
    private void RefreshErrorLoop()
    {
        var voice=voices?[(int)Cue.ErrorDiscovery];
        if(voice==null)return;
        if(errorOwner==null||!errorOwner.isActiveAndEnabled)
        {
            if(voice.loop)ClearErrorLoop();
            return;
        }
        if(!Application.isFocused||SceneLoadingTransition.IsLoading)
        {
            if(voice.isPlaying)voice.Stop();
            return;
        }
        // The trimmed 0.84-second clip already has short edge fades.
        // A single looping source keeps the interval independent of typing/FPS.
        voice.volume=CurrentGain(Specs[(int)Cue.ErrorDiscovery].gain);
        voice.loop=true;
        if(!voice.isPlaying)voice.Play();
    }
    public static void Attach(Button button)
    {
        if(!Application.isPlaying||button==null)return;
        RuruButtonHoverZoom.Attach(button);
        if(button.name=="NextDialogue")return;
        if(instance==null)Install();
        if(instance==null||!instance.bound.Add(button))return;
        button.onClick.AddListener(ButtonClicked);
    }
    private static void ButtonClicked(){Play(Cue.Click);}
    private void OnSceneLoaded(Scene scene,LoadSceneMode mode)
    {
        ClearErrorLoop();
        StopAll();
        bound.RemoveWhere(button=>button==null);
        foreach(var root in scene.GetRootGameObjects())
            foreach(var button in root.GetComponentsInChildren<Button>(true))Attach(button);
    }
    public static void StopCombat()
    {
        if(instance==null||instance.voices==null)return;
        for(int i=0;i<Specs.Length;i++)
            if(Specs[i].combat&&instance.voices[i]!=null)instance.voices[i].Stop();
    }
    public static int UnlockedCount()
    {
        if(!Application.isPlaying)return -1;
#if UNITY_EDITOR
        if(RuruEditorQARunner.Active)return -1;
#endif
        var save=SaveManager.Instance;
        var settings=Resources.Load<StoryFlowSettings>("StoryFlowSettings");
        if(save==null||save.Data==null||settings==null||settings.episodes==null)return -1;
        int clears=StoryFlow.CountClears(save.Data,Resources.Load<SongSelectChartCatalog>("SongSelectChartCatalog"));
        int count=0;
        foreach(var episode in settings.episodes)
            if(StoryFlow.IsUnlocked(episode,save.Data,clears))count++;
        return count;
    }
    public static void CheckUnlock(int before)
    {if(before>=0&&UnlockedCount()>before)unlockPending=true;}
    public static void NotifyUnlock()
    {
        if(unlockPending&&!SceneLoadingTransition.IsLoading&&Application.isFocused)
        {unlockPending=false;Play(Cue.Unlock);}
    }
    private void Update()
    {
        if(Time.unscaledTime>=nextButtonDiscovery)
        {
            nextButtonDiscovery=Time.unscaledTime+.25f;
            foreach(var selectable in Selectable.allSelectablesArray)
                if(selectable is Button button&&button.GetComponent<RuruButtonHoverZoom>()==null)Attach(button);
        }
        if(Time.unscaledTime>=nextPointerSync)
        {
            nextPointerSync=Time.unscaledTime+.10f;
            RuruButtonHoverZoom.SyncPointerHover();
        }
        if(voices==null)return;
        for(int i=0;i<voices.Length;i++)
        {
            var v=voices[i];if(v==null)continue;
            v.volume=CurrentGain(Specs[i].gain);
            if(Specs[i].combat&&AudioListener.pause&&v.isPlaying)v.Stop();
        }
        RefreshErrorLoop();
        if(SceneManager.GetActiveScene().name=="SongSelectScene")NotifyUnlock();
    }
    private void StopAll()
    {
        lastBombFrame=-1;
        if(voices==null)return;
        for(int i=0;i<voices.Length;i++)
        {if(voices[i]!=null)voices[i].Stop();last[i]=-1000f;}
    }
    private void OnApplicationFocus(bool focus){if(!focus)StopAll();}
    private void OnDestroy()
    {
        SceneManager.sceneLoaded-=OnSceneLoaded;
        if(instance==this)instance=null;
        foreach(var button in bound)if(button!=null)button.onClick.RemoveListener(ButtonClicked);
        if(playable!=null)foreach(var clip in playable)if(clip!=null)Destroy(clip);
    }
}
