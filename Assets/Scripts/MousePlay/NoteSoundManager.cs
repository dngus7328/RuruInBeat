using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 《루루 인 비트》의 실제 노트 판정 사운드 관리자.
/// 판정 로직은 소유하지 않으며, 실제 노트 판정/피격 시 호출된다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public class NoteSoundManager : MonoBehaviour
{
    public enum NoteSoundType
    {
        Normal,
        LongStart,
        LongRelease,
        RightTap
    }

    public enum NoteJudgement
    {
        Perfect,
        Great,
        Good,
        Miss
    }

    [System.Serializable]
    public class JudgementClips
    {
        public AudioClip perfect;
        public AudioClip great;
        public AudioClip good;
        public AudioClip miss;

        public AudioClip Get(NoteJudgement judgement)
        {
            switch (judgement)
            {
                case NoteJudgement.Perfect: return perfect;
                case NoteJudgement.Great: return great;
                case NoteJudgement.Good: return good;
                case NoteJudgement.Miss: return miss;
                default: return null;
            }
        }
    }

    [Header("노트 종류별 판정음")]
    [SerializeField] private JudgementClips normal = new JudgementClips();
    [SerializeField] private JudgementClips longStart = new JudgementClips();
    [SerializeField] private JudgementClips longRelease = new JudgementClips();

    [Header("별도 이벤트음")]
    [SerializeField] private AudioClip longHoldTick;
    [SerializeField] private AudioClip pinoHit;

    [Header("음량")]
    [Range(0f, 1f)] [SerializeField] private float noteVolume = 0.7f;
    [Range(0f, 1f)] [SerializeField] private float holdVolume = 0.4f;
    [Range(0f, 1f)] [SerializeField] private float hitVolume = 0.8f;

    // Keep the original recordings. An independent source prevents a right
    // click from pitching a left/wheel sample that is still ringing.
    public const float RightTapPitch = 1.12f;
    private AudioSource source;
    private AudioSource rightTapSource;
    private AudioClip impactAccent;

    public static float GetPlaybackPitch(NoteSoundType type, NoteJudgement judgement)
    {
        return type == NoteSoundType.RightTap && judgement != NoteJudgement.Miss
            ? RightTapPitch : 1f;
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        LoadBuiltInPalette();
        PreloadJudgementClips();
        impactAccent=BuildImpactAccent();
        var rightVoice = new GameObject("RightTapAudio", typeof(AudioSource));
        rightVoice.transform.SetParent(transform, false);
        rightTapSource = rightVoice.GetComponent<AudioSource>();
        rightTapSource.playOnAwake = false;
        rightTapSource.loop = false;
        rightTapSource.spatialBlend = 0f;
        SyncRightTapSource();
    }

    // Shared mouse scene has no manually wired hitsound manager. Install a
    // plain audio-only object after loading it. Nothing is created in the UI.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneAudio()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureMouseModeSound()
    {
        EnsureForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureForScene(scene);
    }

    public static NoteSoundManager EnsureForScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded ||
            !(scene.name == "Mouse" || scene.name == "Tutorial" ||
              scene.name.StartsWith("Mouse_", System.StringComparison.Ordinal)))
            return null;

        foreach (NoteSoundManager candidate in Object.FindObjectsOfType<NoteSoundManager>(true))
            if (candidate != null && candidate.gameObject.scene == scene &&
                candidate.isActiveAndEnabled)
                return candidate;

        GameObject go = new GameObject(
            "MouseNoteJudgementAudio", typeof(AudioSource),
            typeof(NoteSoundManager));
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.GetComponent<NoteSoundManager>();
    }

    private void LoadBuiltInPalette()
    {
        MouseNoteAudioPalette palette =
            Resources.Load<MouseNoteAudioPalette>("MouseNoteAudioPalette");
        if (palette == null)
        {
            Debug.LogWarning("[MouseAudio] MouseNoteAudioPalette missing; " +
                "load/import Assets/Resources/MouseNoteAudioPalette.asset", this);
            return;
        }

        // Respect clips a designer already configured in the Inspector.
        if (normal.perfect == null) normal.perfect = palette.normalPerfect;
        if (normal.great == null) normal.great = palette.normalGreat;
        if (normal.good == null) normal.good = palette.normalGood;
        if (normal.miss == null) normal.miss = palette.normalMiss;
        if (longStart.perfect == null)
            longStart.perfect = palette.longStartPerfect;
        if (longStart.great == null)
            longStart.great = palette.longStartGreat;
        if (longStart.good == null)
            longStart.good = palette.longStartGood;
        if (longStart.miss == null)
            longStart.miss = palette.longStartMiss;
        if (longRelease.perfect == null)
            longRelease.perfect = palette.longReleasePerfect;
        if (longRelease.great == null)
            longRelease.great = palette.longReleaseGreat;
        if (longRelease.good == null)
            longRelease.good = palette.longReleaseGood;
        if (longRelease.miss == null)
            longRelease.miss = palette.longReleaseMiss;
        if (longHoldTick == null)
            longHoldTick = palette.holdTick;
        if (pinoHit == null)
            pinoHit = palette.pinoHit;
    }

    private void PreloadJudgementClips()
    {
        // The current short AudioClips import with preloadAudioData disabled.
        // Load them during scene preparation rather than on the first hit.
        var clips=new System.Collections.Generic.HashSet<AudioClip>();
        foreach(var group in new[]{normal,longStart,longRelease})
        {
            if(group==null)continue;
            clips.Add(group.perfect);clips.Add(group.great);clips.Add(group.good);clips.Add(group.miss);
        }
        clips.Add(longHoldTick);clips.Add(pinoHit);
        foreach(var clip in clips)
            if(clip!=null&&clip.loadState==AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
    }

    private void SyncRightTapSource()
    {
        if (source == null || rightTapSource == null) return;
        rightTapSource.outputAudioMixerGroup = source.outputAudioMixerGroup;
        rightTapSource.volume = source.volume;
        rightTapSource.mute = source.mute;
        rightTapSource.priority = source.priority;
        rightTapSource.panStereo = source.panStereo;
        rightTapSource.reverbZoneMix = source.reverbZoneMix;
        rightTapSource.bypassEffects = source.bypassEffects;
        rightTapSource.bypassListenerEffects = source.bypassListenerEffects;
        rightTapSource.bypassReverbZones = source.bypassReverbZones;
        rightTapSource.ignoreListenerPause = source.ignoreListenerPause;
        rightTapSource.ignoreListenerVolume = source.ignoreListenerVolume;
        rightTapSource.pitch = Mathf.Clamp(source.pitch * RightTapPitch, -3f, 3f);
    }

    /// <summary>노트의 실제 판정이 확정된 순간 한 번 호출.</summary>
    public void PlayJudgement(NoteSoundType noteType, NoteJudgement judgement)
    {
        JudgementClips clips = null;
        switch (noteType)
        {
            case NoteSoundType.Normal:
            case NoteSoundType.RightTap: clips = normal; break;
            case NoteSoundType.LongStart: clips = longStart; break;
            case NoteSoundType.LongRelease: clips = longRelease; break;
        }

        if (clips == null) return;
        bool rightVoice = GetPlaybackPitch(noteType, judgement) != 1f && rightTapSource != null;
        if (rightVoice) SyncRightTapSource();
        AudioClip clip=clips.Get(judgement);
        AudioSource voice=rightVoice?rightTapSource:source;
        float gain=JudgementGain(noteVolume,judgement);
        float accent=clip!=null&&impactAccent!=null?ImpactAccentGain(gain,judgement):0f;
        // Reserve the same gain budget for the accent, preserving volume
        // controls and the source's mixer/pitch. No additional judge event.
        Play(clip,gain-accent,false,voice);
        if(accent>0f)Play(impactAccent,accent,false,voice);
    }

    public static float ImpactAccentGain(float gain,NoteJudgement judgement)
    {
        return Mathf.Clamp01(gain)*(judgement==NoteJudgement.Perfect?.14f:
            judgement==NoteJudgement.Great?.07f:0f);
    }

    private static AudioClip BuildImpactAccent()
    {
        const int rate=48000,count=1440;
        var samples=new float[count];
        uint state=173u;float last=0f;
        for(int i=0;i<count;i++)
        {
            float time=i/(float)rate;
            state=unchecked(state*1664525u+1013904223u);
            float noise=((state>>8)/16777215f)*2f-1f;
            float high=(noise-last)*.5f;last=noise;
            float envelope=Mathf.Min(1f,time/.0006f)*Mathf.Exp(-time*175f)*
                Mathf.Clamp01((count-1-i)/96f);
            samples[i]=envelope*(.48f*Mathf.Sin(2f*Mathf.PI*1850f*time)+.28f*high+
                .20f*Mathf.Sin(2f*Mathf.PI*(690f*time-3400f*time*time)));
        }
        var clip=AudioClip.Create("RuruShortHitAccent",count,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    private void OnDestroy(){if(impactAccent!=null)Destroy(impactAccent);}

    // Preserve original clips and the user volume controls. Only the per-hit gain changes.
    public static float JudgementGain(float baseVolume, NoteJudgement judgement)
    {
        float gain = judgement == NoteJudgement.Perfect ? 1.24f :
            judgement == NoteJudgement.Great ? 1.10f :
            judgement == NoteJudgement.Good ? .95f : 1f;
        return Mathf.Clamp01(baseVolume * gain);
    }

    /// <summary>롱노트 유지 틱이 발생했을 때만 호출.</summary>
    public void PlayLongHoldTick()
    {
        // Existing scroll feedback should remain audible during sustained
        // phrases; keep the same clip, tick throttle and user hitsound gain.
        Play(longHoldTick, Mathf.Clamp01(holdVolume * 1.25f));
    }

    /// <summary>피노가 실제로 피격되었을 때만 호출.</summary>
    public void PlayPinoHit()
    {
        Play(pinoHit, hitVolume, true);
    }

    private void Play(AudioClip clip, float volume, bool useSfxVolume = false,
        AudioSource playbackSource = null)
    {
        if (playbackSource == null) playbackSource = source;
        if (clip == null || volume <= 0f || playbackSource == null) return;

        // Runtime MouseNoteJudgementAudio is spawned dynamically and is not
        // assigned to AudioSettingsManager's serialized AudioSource arrays.
        // Respect saved master + hitsound volumes on each actual playback.
        float multiplier = 1f;
        SaveManager save = SaveManager.Instance;
        if (save != null && save.Data != null)
        {
            multiplier = Mathf.Clamp01(save.Data.masterVolume) *
                Mathf.Clamp01(useSfxVolume
                    ? save.Data.sfxVolume : save.Data.hitSoundVolume);
        }
        if (multiplier > 0f)
            playbackSource.PlayOneShot(clip, Mathf.Clamp01(volume) * multiplier);
    }
}
