using UnityEngine;

// Owned by the result panel, never the chart's DSP audio source.
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class RuruResultMusic : MonoBehaviour
{
    private AudioSource voice;
    private bool prepared, started;
    private bool failedResult;

    // Results are background music, not the foreground performance track.
    public const float ResultMusicGain=.5f;
    public static float MixGain(float master,float music)
        =>ResultMusicGain*Mathf.Clamp01(master)*Mathf.Clamp01(music);

    private void EnsureVoice()
    {
        if(voice!=null)return;
        voice=GetComponent<AudioSource>();
        voice.playOnAwake=false;
        voice.loop=true;
        voice.spatialBlend=0f;
        voice.ignoreListenerPause=true;
        voice.priority=64;
    }

    public void Prepare(bool failed)
    {
        EnsureVoice();
        StopMusic();
        failedResult=failed;
        prepared=true;
    }

    public void StartMusic()
    {
        if(!prepared||started||!isActiveAndEnabled)return;
        EnsureVoice();
        started=true;
        var library=Resources.Load<RuruResultMusicLibrary>(RuruResultMusicLibrary.ResourceName);
        var clip=library!=null?library.Select(failedResult):null;
        // Also support clips placed directly in a Resources folder.
        if(clip==null)clip=Resources.Load<AudioClip>(RuruResultMusicLibrary.ClipName(failedResult));
        if(clip==null)
        {
            Debug.LogWarning("[ResultMusic] Missing "+RuruResultMusicLibrary.ClipName(failedResult)+
                ". Import the original audio into Assets to bind it automatically.",this);
            return;
        }
        voice.clip=clip;
        RefreshVolume();
        voice.Play();
    }

    private void RefreshVolume()
    {
        if(voice==null)return;
        var save=SaveManager.Instance;
        voice.volume=save!=null&&save.Data!=null?MixGain(save.Data.masterVolume,save.Data.musicVolume):ResultMusicGain;
    }

    private void Update()
    {
        if(started)RefreshVolume();
    }

    public void StopMusic()
    {
        if(voice!=null){voice.Stop();voice.clip=null;}
        started=false;
        prepared=false;
    }

    private void OnDisable()=>StopMusic();
}
