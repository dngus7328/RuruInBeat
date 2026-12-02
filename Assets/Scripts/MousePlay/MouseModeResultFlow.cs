using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LuluInBeat.MouseMode.ChartSystem;

/// <summary>
/// Bridges chart completion to the existing monitor power-off transition.
/// The scene's authored frames, note positions and pause panel are untouched.
/// The result console is assembled from independent nine-sliced UI sprites,
/// live chart statistics and the original Pino illustrations.
/// </summary>
[DisallowMultipleComponent]
public sealed class MouseModeResultFlow : MonoBehaviour
{
    private MouseModeChartPlayer chartPlayer;
    private bool clearedForStory;
    private MouseModeChartAsset storyChart;
    private MouseModeBulletDirector bulletDirector;
    private MouseBootSequenceUI bootSequence;
    private MouseRhythmPauseUI pauseUi;
    private GameObject resultPanel;
    private TMP_Text songLabel;
    private TMP_Text resultLabel, newRecordLabel;
    private CanvasGroup outcomeReveal, portraitReveal;
    private Image outcomeAccent, outcomeEcho, scoreSweep;
    private RectTransform outcomeMotion;
    private RectTransform beatWaveRoot;
    private Image[][] beatWaveLines;
    private const int WaveSegments=24;
    private AudioSource resultBeatSource;
    private AudioClip resultBeatClip;
    private bool beatCuePlayed;
    private Vector2 outcomeRest;
    private string achievement="CLEAR";
    private Color achievementColor=Color.white;
    private bool fullMotion;
    private TMP_Text scoreLabel;
    private TMP_Text rankLabel;
    private TMP_Text[] judgmentValues;
    private TMP_Text[] detailValues;
    private RectTransform scoreFill;
    private TMP_Text reactionLabel;
    private Image pinoResultPortrait;
    private Image resultBackdrop;
    private CanvasGroup rankReveal;
    private TMP_Text failedOverlay;
    private RectTransform portraitMotion;
    private Vector2 portraitRest;
    private int finalScore;
    private string finalRank;
    private float revealStart = -1f;
    private bool revealComplete;
    private bool actionsReady;
    private int unlockAfterFrame;
    private const float ScoreRevealSeconds = .60f;
    private const float PortraitSlideSeconds = .26f;
    private bool finished;
    private Button[] resultKeyboardButtons;
    private int resultKeyboardIndex=1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneBootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapDirectPlay()
    {
        Bootstrap(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Bootstrap(scene);
    }

    private static void Bootstrap(Scene scene)
    {
        if (!scene.IsValid() || scene.name != "Mouse")
            return;

        foreach (Canvas candidate in FindObjectsOfType<Canvas>(true))
        {
            if (candidate.gameObject.scene != scene ||
                candidate.name != "GameplayCanvas")
                continue;

            if (candidate.GetComponent<MouseModeResultFlow>() == null)
                candidate.gameObject.AddComponent<MouseModeResultFlow>();
            return;
        }

        Debug.LogWarning("[MouseResult] GameplayCanvas not found in Mouse scene.");
    }

    private void Awake()
    {
        chartPlayer = FindObjectOfType<MouseModeChartPlayer>();
        bulletDirector = FindObjectOfType<MouseModeBulletDirector>();
        bootSequence = FindObjectOfType<MouseBootSequenceUI>();
        pauseUi = FindObjectOfType<MouseRhythmPauseUI>();

        if (chartPlayer == null)
        {
            Debug.LogWarning("[MouseResult] Missing MouseModeChartPlayer.");
            enabled = false;
            return;
        }

        chartPlayer.SongCompleted += OnSongCompleted;
        if (bulletDirector != null)
            bulletDirector.StabilityDepleted += OnStabilityDepleted;

        BuildFallbackPanel();
        if (bootSequence != null)
            bootSequence.BindResultPanelIfMissing(resultPanel);
    }

    private void OnDestroy()
    {
        ReleaseBeatCue();
        if (chartPlayer != null)
            chartPlayer.SongCompleted -= OnSongCompleted;
        if (bulletDirector != null)
            bulletDirector.StabilityDepleted -= OnStabilityDepleted;
    }

    // Presentation starts only after the existing power-off routine exposes
    // the actual result panel. Captured statistics and saved score never tick.
    private void Update()
    {
        if(!finished || resultPanel==null || !resultPanel.activeInHierarchy ||
            SceneLoadingTransition.IsLoading)return;
        if(revealStart<0f)revealStart=Time.unscaledTime;
        float elapsed=Mathf.Max(0f,Time.unscaledTime-revealStart);
        if(!revealComplete)
        {
            bool skip=Application.isFocused &&
                (Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1)||
                 RuruDialogueTools.SubmitPressed()||Input.GetKeyDown(KeyCode.Escape));
            if(skip)
            {
                if(resultBeatSource!=null)resultBeatSource.Stop();
                CompleteReveal();
                return; // Never interpret the same input as a result action.
            }
            if(!beatCuePlayed&&elapsed>=OutcomeStart()&&elapsed<RevealDuration())
            {
                beatCuePlayed=true;
                PlayBeatCue(elapsed-OutcomeStart());
            }
            ApplyReveal(elapsed);
            if(elapsed>=RevealDuration())
                CompleteReveal();
            return;
        }
        if(!actionsReady)
        {
            // Wait for the skip press to be released, including the UI
            // EventSystem's pointer-up/submit processing frame.
            if(Time.frameCount<=unlockAfterFrame||Input.GetMouseButton(0)||Input.GetMouseButton(1)||
                Input.GetKey(KeyCode.Return)||Input.GetKey(KeyCode.KeypadEnter)||
                Input.GetKey(KeyCode.Space)||Input.GetKey(KeyCode.Escape))
            {
                unlockAfterFrame=Time.frameCount+1;
                return;
            }
            SetResultActionsEnabled(true);
            actionsReady=true;
        }
        if(portraitMotion!=null)
            portraitMotion.anchoredPosition=portraitRest+Vector2.up*
                (fullMotion?Mathf.Sin(Mathf.Max(0f,elapsed-RevealDuration())*2f*Mathf.PI/3f)*3f:0f);
        if(!Application.isFocused)return;
        if(Input.GetKeyDown(KeyCode.Escape)){ReturnToSongs();return;}
        RuruDialogueTools.NavigateButtons(resultKeyboardButtons,ref resultKeyboardIndex);
    }

    private static float ScoreDuration(int score)=>score>0?ScoreRevealSeconds:0f;

    public static int ScoreAtRevealTime(int score,float elapsed)
    {
        int target=Mathf.Clamp(score,0,1000000);
        if(target==0||elapsed>=ScoreRevealSeconds)return target;
        float t=Mathf.Clamp01(elapsed/ScoreRevealSeconds);
        // Cubic ease-out, integer display only.
        return Mathf.Clamp(Mathf.RoundToInt(target*(1f-Mathf.Pow(1f-t,3f))),0,target);
    }

    public static float RankRevealDuration(string rank)
    {
        switch(rank)
        {
            case "SS":return .44f;
            case "S":return .36f;
            case "A":return .30f;
            case "B":return .26f;
            case "C":return .34f;
            default:return .38f;
        }
    }

    private static float Ease(float t)
    {
        t=Mathf.Clamp01(t);
        return t*t*(3f-2f*t);
    }

    public static float RankRevealScale(string rank,float progress)
    {
        float t=Mathf.Clamp01(progress);
        if(rank=="F")return Mathf.Lerp(.94f,1f,Ease(t));
        if(rank=="C")return Mathf.Lerp(.91f,1f,Ease(t));
        float from=rank=="SS"?.78f:rank=="S"?.84f:.90f;
        float peak=rank=="SS"?1.16f:rank=="S"?1.11f:rank=="A"?1.065f:1.025f;
        return t<.48f?Mathf.Lerp(from,peak,1f-Mathf.Pow(1f-t/.48f,3f)):
            Mathf.Lerp(peak,1f,Ease((t-.48f)/.52f));
    }

    public static string AchievementForResult(bool failed,int total,int perfect,int great,int good,
        int miss,int emptyClick,int hitCount,int maxCombo)
    {
        if(failed)return "FAILED";
        if(total<=0||miss!=0||emptyClick!=0||maxCombo!=total||
            (long)perfect+great+good!=total)return "CLEAR";
        if(perfect==total&&great==0&&good==0)
            return hitCount==0?"ALL PERFECT!":"PERFECT COMBO!";
        return "FULL COMBO!";
    }

    public static float AchievementDuration(string outcome)
    {
        switch(outcome)
        {
            case "ALL PERFECT!":return .55f;
            case "PERFECT COMBO!":return .44f;
            case "FULL COMBO!":return .34f;
            case "FAILED":return .40f;
            default:return .25f;
        }
    }

    private static Color AchievementColor(string outcome)
    {
        switch(outcome)
        {
            case "ALL PERFECT!":return new Color32(191,232,225,255);
            case "PERFECT COMBO!":return new Color32(223,171,225,255);
            case "FULL COMBO!":return RankColor("C");
            case "FAILED":return RankColor("F");
            default:return RuruConsoleUI.Paper;
        }
    }

    // Result-only visual and audio timing. Never changes score or chart time.
    public static int ResultBeatCount(string outcome)
    {
        return outcome=="ALL PERFECT!"||outcome=="PERFECT COMBO!"?2:1;
    }

    public static float ResultBeatOffset(string outcome,int index)
    {
        if(index==0)return .025f;
        return outcome=="ALL PERFECT!"?.245f:.205f;
    }

    private static float BeatStrength(string outcome)
    {
        switch(outcome)
        {
            case "ALL PERFECT!":return 1f;
            case "PERFECT COMBO!":return .66f;
            case "FULL COMBO!":return .48f;
            case "FAILED":return .18f;
            default:return .23f;
        }
    }

    public static float ResultBeatPulse(string outcome,float seconds)
    {
        float duration=AchievementDuration(outcome);
        if(seconds<0f||seconds>=duration)return 0f;
        float energy=0f;
        for(int i=0;i<ResultBeatCount(outcome);i++)
        {
            float age=seconds-ResultBeatOffset(outcome,i);
            float life=Mathf.Min(.28f,duration-ResultBeatOffset(outcome,i));
            if(age<=0f||age>=life)continue;
            float rise=Mathf.Min(.045f,life*.25f);
            float pulse=age<rise?age/rise:Mathf.Pow(1f-(age-rise)/(life-rise),2f);
            energy=Mathf.Max(energy,pulse*(i==0?.85f:1f));
        }
        return energy*BeatStrength(outcome);
    }

    public static Color ResultGradientColor(string value,bool top)
    {
        switch(value)
        {
            case "ALL PERFECT!":return top?new Color32(244,235,255,255):new Color32(151,224,207,255);
            case "PERFECT COMBO!":return top?new Color32(232,219,255,255):new Color32(235,143,190,255);
            case "FULL COMBO!":return top?new Color32(229,255,246,255):new Color32(124,205,182,255);
            case "CLEAR":return RuruConsoleUI.Paper;
            case "FAILED":return top?new Color32(255,191,198,255):new Color32(239,113,133,255);
            default:
                Color rank=RankColor(value);
                return top?Color.Lerp(rank,Color.white,.48f):rank;
        }
    }

    private static void SetResultGradient(TMP_Text label,string value)
    {
        if(label==null)return;
        Color top=ResultGradientColor(value,true),bottom=ResultGradientColor(value,false);
        label.color=Color.white;
        label.colorGradient=new VertexGradient(top,top,bottom,bottom);
        label.enableVertexGradient=true;
    }

    private Color WaveColor(int index)
    {
        if(achievement=="ALL PERFECT!")
            return index==0?new Color32(192,172,229,255):new Color32(157,222,201,255);
        return ResultGradientColor(achievement,index==0);
    }

    private void BuildBeatWave(RectTransform stage)
    {
        // Transient geometry along the existing header rule; not a new panel.
        beatWaveRoot=RuruConsoleUI.Region(stage,"BeatResonance",.055f,.870f,.945f,.900f);
        beatWaveLines=new Image[2][];
        for(int wave=0;wave<2;wave++)
        {
            beatWaveLines[wave]=new Image[WaveSegments];
            for(int i=0;i<WaveSegments;i++)
            {
                var go=new GameObject("Wave"+wave+"_"+i,typeof(RectTransform),typeof(Image));
                go.layer=stage.gameObject.layer;
                var line=go.GetComponent<Image>();
                var rt=line.rectTransform;
                rt.SetParent(beatWaveRoot,false);
                rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
                line.raycastTarget=false;
                line.enabled=false;
                beatWaveLines[wave][i]=line;
            }
        }
    }

    private void ApplyBeatWave(float seconds)
    {
        if(beatWaveLines==null||beatWaveRoot==null)return;
        float width=beatWaveRoot.rect.width,height=beatWaveRoot.rect.height;
        float duration=AchievementDuration(achievement);
        for(int w=0;w<beatWaveLines.Length;w++)
        {
            float age=seconds-ResultBeatOffset(achievement,w);
            float life=Mathf.Min(.30f,duration-ResultBeatOffset(achievement,w));
            bool visible=fullMotion&&w<ResultBeatCount(achievement)&&age>0f&&age<life&&width>0f&&height>0f;
            float t=visible?Mathf.Clamp01(age/life):0f;
            float envelope=visible?Mathf.Sin(Mathf.PI*t)*BeatStrength(achievement):0f;
            float center=w==0?Mathf.Lerp(.91f,.09f,t):Mathf.Lerp(.09f,.91f,t);
            float span=Mathf.Lerp(.10f,.24f,t);
            for(int i=0;i<WaveSegments;i++)
            {
                var line=beatWaveLines[w][i];
                float u0=i/(float)WaveSegments,u1=(i+1)/(float)WaveSegments;
                float x0=center+(u0-.5f)*span,x1=center+(u1-.5f)*span;
                bool show=visible&&x0>=0f&&x1<=1f;
                line.enabled=show;
                if(!show)continue;
                float amp=height*.43f*envelope;
                // A damped wave packet with soft endpoints, rather than ECG peaks.
                float y0=amp*Mathf.Sin(u0*Mathf.PI*4f)*Mathf.Pow(Mathf.Sin(u0*Mathf.PI),2f);
                float y1=amp*Mathf.Sin(u1*Mathf.PI*4f)*Mathf.Pow(Mathf.Sin(u1*Mathf.PI),2f);
                var a=new Vector2((x0-.5f)*width,y0);
                var b=new Vector2((x1-.5f)*width,y1);
                var d=b-a;
                var rt=line.rectTransform;
                rt.anchoredPosition=(a+b)*.5f;
                rt.sizeDelta=new Vector2(d.magnitude+1f,Mathf.Max(1f,height*.075f));
                rt.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
                line.color=WithAlpha(WaveColor(w),envelope*.92f);
            }
        }
    }

    // Short original synthesized UI cue, not music or a hitsound. One source
    // per result screen, with the same offsets as the visible beat packets.
    private void PlayBeatCue(float late)
    {
        var save=SaveManager.Instance;
        float volume=save!=null&&save.Data!=null?
            Mathf.Clamp01(save.Data.masterVolume)*Mathf.Clamp01(save.Data.sfxVolume):1f;
        if(volume<=0f||resultPanel==null)return;
        if(resultBeatSource==null)
        {
            var go=new GameObject("ResultBeatAudio",typeof(AudioSource));
            go.transform.SetParent(resultPanel.transform,false);
            resultBeatSource=go.GetComponent<AudioSource>();
            resultBeatSource.playOnAwake=false;
            resultBeatSource.loop=false;
            resultBeatSource.spatialBlend=0f;
        }
        ReleaseBeatCue();
        const int rate=44100;
        float duration=OutcomeDuration();
        int length=Mathf.Max(1,Mathf.CeilToInt(duration*rate));
        var samples=new float[length];
        int count=fullMotion?ResultBeatCount(achievement):1;
        for(int i=0;i<count;i++)
        {
            int start=Mathf.RoundToInt(ResultBeatOffset(achievement,i)*rate);
            float strength=BeatStrength(achievement)*(i==0?.85f:1f);
            float baseHz=achievement=="FAILED"?78f:i==0?105f:130f;
            for(int k=start;k<length;k++)
            {
                float t=(k-start)/(float)rate;
                if(t>=.19f)break;
                float attack=Mathf.Min(1f,t/.007f);
                float tail=Mathf.Clamp01((duration-k/(float)rate)/.015f);
                float decay=Mathf.Exp(-t*24f);
                float thump=Mathf.Sin(2f*Mathf.PI*(baseHz*t+1.7f*(1f-Mathf.Exp(-t*35f))));
                float chime=achievement=="FAILED"?0f:Mathf.Sin(2f*Mathf.PI*(i==0?440f:660f)*t)*Mathf.Exp(-t*37f);
                samples[k]+=attack*tail*strength*(.49f*decay*thump+.12f*chime);
            }
        }
        for(int i=0;i<samples.Length;i++)samples[i]=Mathf.Clamp(samples[i],-.75f,.75f);
        resultBeatClip=AudioClip.Create("Ruru_ResultBeat",length,1,rate,false);
        resultBeatClip.SetData(samples,0);
        resultBeatSource.clip=resultBeatClip;
        resultBeatSource.volume=volume*.72f;
        resultBeatSource.timeSamples=Mathf.Clamp(Mathf.RoundToInt(late*rate),0,length-1);
        resultBeatSource.Play();
    }

    private void ReleaseBeatCue()
    {
        if(resultBeatSource!=null)
        {
            resultBeatSource.Stop();
            resultBeatSource.clip=null;
        }
        if(resultBeatClip!=null){Destroy(resultBeatClip);resultBeatClip=null;}
    }

    private static Vector2 PortraitReactionOffset(string rank,float t)
    {
        if(t<=0f||t>=1f)return Vector2.zero;
        float pulse=Mathf.Sin(t*Mathf.PI);
        switch(rank)
        {
            case "SS":return Vector2.up*(12f*pulse)+Vector2.left*(3f*Mathf.Sin(t*2f*Mathf.PI));
            case "S":return Vector2.up*(8f*pulse);
            case "A":return Vector2.up*(5f*pulse);
            case "B":return Vector2.right*(4f*pulse);
            case "C":return Vector2.down*(4f*pulse);
            default:return Vector2.down*(6f*pulse);
        }
    }

    private float RankDuration()=>fullMotion?RankRevealDuration(finalRank):.18f;
    private float OutcomeDuration()=>fullMotion?AchievementDuration(achievement):.12f;
    private float OutcomeStart()=>ScoreDuration(finalScore)+RankDuration()*.65f;
    private float RevealDuration()=>Mathf.Max(PortraitSlideSeconds,
        Mathf.Max(ScoreDuration(finalScore)+RankDuration(),OutcomeStart()+OutcomeDuration()));

    public static Vector2 AchievementOffset(string outcome,float progress)
    {
        float t=Mathf.Clamp01(progress),rest=1f-Ease(t);
        if(t>=1f)return Vector2.zero;
        switch(outcome)
        {
            case "ALL PERFECT!":return new Vector2(0f,-14f*rest+5f*Mathf.Sin(Mathf.PI*t));
            case "PERFECT COMBO!":return new Vector2(22f*rest,0f);
            case "FULL COMBO!":return new Vector2(0f,-9f*rest);
            case "FAILED":return new Vector2(0f,10f*rest);
            default:return new Vector2(8f*rest,0f);
        }
    }

    public static Color RankColor(string rank)
    {
        switch(rank)
        {
            case "SS":return new Color32(243,209,140,255);
            case "S":return new Color32(247,166,183,255);
            case "A":return new Color32(192,172,229,255);
            case "B":return new Color32(158,188,231,255);
            case "C":return new Color32(157,222,201,255);
            default:return new Color32(239,113,133,255);
        }
    }

    private void ApplyReveal(float elapsed)
    {
        int shown=ScoreAtRevealTime(finalScore,elapsed);
        if(scoreLabel!=null)scoreLabel.text=FormatScoreDisplay(shown);
        if(scoreFill!=null)scoreFill.anchorMax=new Vector2(shown/1000000f,1f);
        float rankTime=elapsed-ScoreDuration(finalScore);
        float p=Mathf.Clamp01(rankTime/RankDuration());
        float beatTime=elapsed-OutcomeStart();
        float q=Mathf.Clamp01(beatTime/OutcomeDuration());
        float beat=fullMotion?ResultBeatPulse(achievement,beatTime):0f;
        ApplyBeatWave(beatTime);
        if(rankReveal!=null)
        {
            rankReveal.alpha=rankTime<0f?0f:Ease(p*3f);
            rankReveal.transform.localScale=Vector3.one*(fullMotion?RankRevealScale(finalRank,p)*(1f+.045f*beat):1f);
        }
        if(outcomeReveal!=null)outcomeReveal.alpha=Ease(q*2.8f);
        if(outcomeMotion!=null)
        {
            outcomeMotion.anchoredPosition=outcomeRest+(fullMotion?AchievementOffset(achievement,q):Vector2.zero);
            outcomeMotion.localScale=Vector3.one*(1f+.035f*beat);
        }
        if(newRecordLabel!=null)newRecordLabel.color=WithAlpha(RuruConsoleUI.Mint,Ease((q-.25f)/.75f));
        bool combo=achievement=="FULL COMBO!"||achievement=="PERFECT COMBO!"||achievement=="ALL PERFECT!";
        if(outcomeAccent!=null)
        {
            outcomeAccent.rectTransform.anchorMin=new Vector2(fullMotion?Mathf.Lerp(.96f,.04f,Ease(q)):.04f,.04f);
            outcomeAccent.color=WithAlpha(achievementColor,combo?Ease(q)*.9f:0f);
        }
        if(outcomeEcho!=null)
        {
            outcomeEcho.color=WithAlpha(achievementColor,beat*.80f);
            outcomeEcho.rectTransform.anchorMin=new Vector2(Mathf.Lerp(.96f,.04f,Ease(q)),.10f);
        }
        if(scoreSweep!=null)
        {
            float fill=shown/1000000f;
            float lead=fill*(beat>0f?Ease(Mathf.Repeat(Mathf.Max(0f,beatTime-.025f)*4.5f,1f)):Ease(p));
            scoreSweep.rectTransform.anchorMin=new Vector2(Mathf.Max(0f,lead-.16f),0f);
            scoreSweep.rectTransform.anchorMax=new Vector2(lead,1f);
            float strength=finalRank=="SS"?.85f:finalRank=="S"?.65f:finalRank=="A"?.35f:0f;
            scoreSweep.color=WithAlpha(RuruConsoleUI.Paper,fullMotion?Mathf.Max(beat*.88f,strength*Mathf.Max(0f,Mathf.Sin(p*Mathf.PI))):0f);
        }
        if(scoreFill!=null)
            scoreFill.GetComponent<Image>().color=Color.Lerp(RankColor(finalRank),achievementColor,beat*.55f);
        if(failedOverlay!=null)
            failedOverlay.color=WithAlpha(failedOverlay.color,finalRank=="F"?Ease(q):0f);
        if(portraitMotion!=null)
        {
            float t=Mathf.Clamp01(elapsed/PortraitSlideSeconds);
            Vector2 response=PortraitReactionOffset(finalRank,p);
            response+=(achievement=="FAILED"?Vector2.down:Vector2.up)*(14f*beat);
            portraitMotion.anchoredPosition=portraitRest+(fullMotion?
                Vector2.left*(110f*Mathf.Pow(1f-t,3f))+response:Vector2.zero);
            if(portraitReveal!=null)portraitReveal.alpha=Ease(fullMotion?t*1.5f:elapsed/.12f);
        }
    }

    private static Color WithAlpha(Color c,float alpha){c.a=alpha;return c;}

    private void SetResultActionsEnabled(bool enabled)
    {
        if(resultKeyboardButtons==null)return;
        foreach(var button in resultKeyboardButtons)
            if(button!=null)button.interactable=enabled;
    }

    private void CompleteReveal()
    {
        ApplyReveal(RevealDuration()+.001f);
        if(rankReveal!=null){rankReveal.alpha=1f;rankReveal.transform.localScale=Vector3.one;}
        if(portraitMotion!=null)portraitMotion.anchoredPosition=portraitRest;
        if(portraitReveal!=null)portraitReveal.alpha=1f;
        if(outcomeReveal!=null)outcomeReveal.alpha=1f;
        if(outcomeMotion!=null){outcomeMotion.anchoredPosition=outcomeRest;outcomeMotion.localScale=Vector3.one;}
        ApplyBeatWave(-1f);
        if(outcomeEcho!=null)outcomeEcho.color=WithAlpha(achievementColor,0f);
        if(scoreSweep!=null)scoreSweep.color=WithAlpha(RuruConsoleUI.Paper,0f);
        revealComplete=true;
        actionsReady=false;
        unlockAfterFrame=Time.frameCount+1;
        SetResultActionsEnabled(false);
    }

    private void OnSongCompleted()
    {
        // If the final judgement depleted stability in this frame,
        // never display CLEAR while the director is waiting to stop.
        Finish(bulletDirector != null && bulletDirector.ShouldFailAtSongEnd);
    }

    private void OnStabilityDepleted()
    {
        Finish(true);
    }

    private void Finish(bool stabilityFailed)
    {
        if (finished || chartPlayer == null)
            return;
        finished = true;

        // Capture *before* StopChart clears runtime note visuals.
        int score = bulletDirector != null ? bulletDirector.FinalScore : chartPlayer.Score;
        score = Mathf.Clamp(score, 0, 1000000);

        // Completing the song without losing stability is not an automatic
        // clear. A C rank (600,000) is the minimum passing score; anything
        // below it fails and must not be recorded as a cleared song.
        bool failed = stabilityFailed || score < 600000;
        int hitCount = bulletDirector != null ? bulletDirector.HitCount : 0;
        int perfect = chartPlayer.PerfectCount;
        int great = chartPlayer.GreatCount;
        int good = chartPlayer.GoodCount;
        int miss = chartPlayer.MissCount;
        MouseModeChartAsset selection = MouseModeSongSelection.CurrentChart != null
            ? MouseModeSongSelection.CurrentChart : chartPlayer.ActiveChartAsset;

        clearedForStory = !failed;
        storyChart = selection;
        string songId = selection != null && selection.data != null
            ? selection.data.songId : null;
        SaveManager save = SaveManager.Instance;
        bool newBest = !failed && save != null &&
            save.RecordClearedSong(songId, score, chartPlayer.MaxCombo);
        int bestScore = save != null ? save.GetBestScore(songId) : score;

        PresentResult(selection,score,failed,newBest,bestScore,hitCount,
            perfect,great,good,miss,chartPlayer.MaxCombo,chartPlayer.EmptyClickCount,chartPlayer.AccuracyPercent,chartPlayer.TotalJudgementCount);

        chartPlayer.StopChart();
        if (bulletDirector != null)
            bulletDirector.enabled = false;
        if (pauseUi != null)
            pauseUi.enabled = false;

        if (bootSequence != null)
            bootSequence.ShowResultsAfterPowerOff();
        else if (resultPanel != null)
        {
            resultPanel.SetActive(true);
            resultPanel.transform.SetAsLastSibling();
        }
    }

    private void PresentResult(MouseModeChartAsset selection,int score,bool failed,bool newBest,int bestScore,
        int hitCount,int perfect,int great,int good,int miss,int maxCombo,int emptyClick,float accuracy,int totalJudgements)
    {
        if (songLabel != null)
            songLabel.text = selection != null
                ? MouseModeSongSelection.DisplayTitle(selection) : "SONG RESULT";
        achievement=AchievementForResult(failed,totalJudgements,perfect,great,good,miss,emptyClick,hitCount,maxCombo);
        achievementColor=AchievementColor(achievement);
        ReleaseBeatCue();
        beatCuePlayed=false;
        ApplyBeatWave(-1f);
        if(outcomeMotion!=null)outcomeMotion.localScale=Vector3.one;
        if(resultLabel!=null){resultLabel.text=achievement;SetResultGradient(resultLabel,achievement);}
        if(newRecordLabel!=null)
        {
            newRecordLabel.text=!failed&&newBest?"NEW RECORD!":string.Empty;
            newRecordLabel.color=WithAlpha(RuruConsoleUI.Mint,0f);
        }
        var settings=SaveManager.Instance;
        fullMotion=settings==null||settings.Data==null||settings.Data.effectDisplay;
        if(outcomeReveal!=null)outcomeReveal.alpha=0f;
        if(portraitReveal!=null)portraitReveal.alpha=0f;
        if(outcomeAccent!=null)outcomeAccent.color=WithAlpha(achievementColor,0f);
        if(outcomeEcho!=null)outcomeEcho.color=WithAlpha(achievementColor,0f);
        if(scoreSweep!=null)scoreSweep.color=WithAlpha(RuruConsoleUI.Paper,0f);
        finalScore=score;
        finalRank=failed?"F":RankForScore(score);
        if(reactionLabel!=null)
        {
            string reaction=ReactionForRank(finalRank);
            if(!RuruConsoleUI.EnsureGlyphs(reactionLabel.font,reaction))
                Debug.LogWarning("Result dialogue contains missing glyphs in Paperlogy: "+reaction);
            reactionLabel.text=reaction;
        }
        if(resultBackdrop!=null)
        {
            resultBackdrop.sprite=selection!=null?selection.backgroundImage:null;
            resultBackdrop.enabled=resultBackdrop.sprite!=null;
        }
        if(pinoResultPortrait!=null)
        {
            // The shared theme holds direct serialized references to the
            // user's six original Assets/Image2/피노_<rank>.png sprites.
            // These dependencies are included in Player builds as well.
            var theme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
            var portrait=theme!=null?theme.GetPinoResultPortrait(finalRank):null;
            if(portrait==null)
                Debug.LogError("Missing dedicated Pino result portrait: "+finalRank);
            pinoResultPortrait.sprite=portrait;
            pinoResultPortrait.gameObject.SetActive(portrait!=null);
        }
        if(scoreLabel!=null)scoreLabel.text=FormatScoreDisplay(0);
        if(rankLabel!=null)
        {
            rankLabel.text=finalRank;
            SetResultGradient(rankLabel,finalRank);
        }
        if(rankReveal!=null){rankReveal.alpha=0f;rankReveal.transform.localScale=Vector3.one;}
        if(failedOverlay!=null)failedOverlay.color=WithAlpha(RankColor("F"),0f);
        revealStart=-1f;
        revealComplete=false;
        actionsReady=false;
        SetResultActionsEnabled(false);
        if (judgmentValues != null)
        {
            int[] values=DisplayedJudgments(perfect,great,good,miss,emptyClick,hitCount);
            for(int i=0;i<values.Length;i++) judgmentValues[i].text=values[i].ToString("N0");
        }
        if(detailValues!=null)
        {
            string[] values={maxCombo.ToString("N0"),accuracy.ToString("0.0")+"%",
                bestScore.ToString("N0")};
            for(int i=0;i<values.Length;i++) detailValues[i].text=values[i];
        }
        if(scoreFill!=null)
        {
            scoreFill.anchorMax=new Vector2(0f,1f);
            scoreFill.GetComponent<Image>().color=RankColor(finalRank);
        }

    }

#if UNITY_EDITOR
    // Preview uses the exact same presenter and reveal animation without
    // invoking Finish or RecordClearedSong. These are synthetic QA values.
    public void EditorQAPreview(string rank,bool newBest,int sampleAchievement=0)
    {
        if(!RuruEditorQARunner.Active||chartPlayer==null||resultPanel==null)return;
        bool failed=sampleAchievement==0&&rank=="F";
        finished=true;
        clearedForStory=false;
        storyChart=null;
        var selection=chartPlayer.ActiveChartAsset;
        int count=0;
        if(selection!=null&&selection.data!=null)
            foreach(var note in selection.data.notes)
                if(note!=null&&(note.kind!=MouseModeNoteKind.Wheel||note.endBeat>note.beat))
                    count+=note.kind==MouseModeNoteKind.Wheel?2:1;
        count=Mathf.Max(1,count);
        float p=rank=="SS"?1f:rank=="S"?.86f:rank=="A"?.65f:rank=="B"?.50f:rank=="C"?.35f:.20f;
        float g=rank=="SS"?0f:rank=="S"?.10f:rank=="A"?.25f:rank=="B"?.25f:rank=="C"?.30f:.25f;
        float d=rank=="SS"?0f:rank=="S"?.03f:rank=="A"?.06f:rank=="B"?.15f:rank=="C"?.20f:.25f;
        int perfect=Mathf.Clamp(Mathf.RoundToInt(count*p),0,count);
        int great=Mathf.Clamp(Mathf.RoundToInt(count*g),0,count-perfect);
        int good=Mathf.Clamp(Mathf.RoundToInt(count*d),0,count-perfect-great);
        int hitCount=rank=="SS"?0:failed?5:1;
        if(sampleAchievement==1)
        {
            great=Mathf.Clamp(Mathf.RoundToInt(count*.30f),1,count);
            perfect=count-great;good=0;hitCount=0;
        }
        else if(sampleAchievement==2||sampleAchievement==3)
        {
            perfect=count;great=good=0;hitCount=sampleAchievement==2?1:0;
        }
        int miss=count-perfect-great-good;
        int maxCombo=miss==0?count:Mathf.Max(0,perfect/2);
        float earned=perfect+.8f*great+.5f*good;
        float accuracy=earned*100f/count;
        int score=MouseModeBulletDirector.CalculateBattleScore(Mathf.RoundToInt(1000000f*earned/count),hitCount);
        failed=failed||score<600000;
        PresentResult(selection,score,failed,newBest&&!failed,newBest&&!failed?score:Mathf.Max(score,900000),
            hitCount,perfect,great,good,miss,maxCombo,0,accuracy,count);
        chartPlayer.StopChart();
        chartPlayer.enabled=false;
        if(bulletDirector!=null)bulletDirector.enabled=false;
        if(pauseUi!=null)pauseUi.enabled=false;
        if(bootSequence!=null)bootSequence.EditorQAStopForResult();
        resultPanel.SetActive(true);
        resultPanel.transform.SetAsLastSibling();
    }
#endif

    private static string ReactionForRank(string rank)
    {
        var lines=ReactionLines(rank);
        return lines[UnityEngine.Random.Range(0,lines.Length)];
    }

    public static string[] ReactionLines(string rank)
    {
        string[] lines;
        switch(rank)
        {
            case "SS": lines=new[]
            {
                "완벽한 연주였어! 빈틈이 하나도 없었네.",
                "우와, 박자도 회피도 정말 정확했어!",
                "이 구역은 깔끔하게 정리됐어!",
                "와아! 이 정도면 축하 파티를 열어야겠는데?",
                "헤헤, 오늘은 날개 좀 펴고 다녀도 되겠어!",
                "이렇게 신나는 정리는 처음인걸!",
                "짜잔! 오늘은 만점까지 도착했어!",
                "한 곡 더? 지금이라면 뭐든 해낼 것 같아!",
                "기분 좋아! 날개가 저절로 움직이네!",
                "이 정도면 박자의 요정이라 불러도 되겠지?"
            };break;
            case "S": lines=new[]
            {
                "좋았어! 거의 모든 박자를 잡았네.",
                "이 정도면 정말 멋진 연주야!",
                "안정적이었어. 조금만 더 하면 완벽하겠는데?",
                "만점이 코앞이네! 조금만 더!",
                "헤헤, 제법 멋지게 날아다녔지?",
                "이 기세라면 다음 곡도 기대되는걸?",
                "우와, 방금 꽤 근사했어!",
                "조금 아쉽지만 이 정도면 대성공이야!",
                "좋아! 오늘은 날개가 가벼운걸!",
                "다음에는 더 멋진 기록을 노려 보자!"
            };break;
            case "A": lines=new[]
            {
                "잘했어! 리듬이 꽤 안정적이었어.",
                "좋은 흐름이었어. 다음에도 이대로!",
                "어려운 구간도 잘 넘겼네!",
                "박자에 맞춰 날아가는 건 역시 즐거워!",
                "좋아! 이제 제법 감이 잡혔어.",
                "조금만 더 다듬으면 S도 가능하겠는데?",
                "한숨 돌리고 다음 곡도 가 볼까?",
                "오늘의 정리는 이 정도면 훌륭해!",
                "헤헤, 연습한 보람이 있네!",
                "이 느낌을 기억해 두면 좋겠어."
            };break;
            case "B": lines=new[]
            {
                "끝까지 잘 버텼어! 조금 더 익혀 볼까?",
                "좋아, 이번 구역도 정리했어!",
                "다음에는 박자를 조금 더 정확하게 맞춰 보자.",
                "후우, 이제 날개 좀 쉬어도 되겠지?",
                "조금 정신없었지만 해냈어!",
                "다음에는 한 박자씩 여유를 가져 보자.",
                "휴! 끝까지 왔으니 일단 성공이야.",
                "박자랑 회피를 함께하는 건 쉽지 않네.",
                "한 번 더 하면 좀 더 익숙해질 거야!",
                "좋아, 조금씩 나아가고 있어!"
            };break;
            case "C": lines=new[]
            {
                "해냈어! 한 번 더 하면 더 좋아질 거야.",
                "아슬아슬했지만 끝까지 도착했네.",
                "좋아. 천천히 흐름을 익혀 보자.",
                "으앗, 날개가 아직도 떨리는 것 같아.",
                "헤헤... 그래도 클리어는 클리어니까!",
                "다음엔 조금 더 여유 있게 날아 보자.",
                "후우, 잠깐만 쉬었다 갈까?",
                "박자에 몸을 맡기는 연습부터 해 보자!",
                "조금 힘들었지만 끝까지 왔네!",
                "이번엔 이걸로 만족! 다음엔 더 잘할 거야."
            };break;
            default: lines=new[]
            {
                "아쉽네. 다시 한 번 해 볼까?",
                "괜찮아, 다음에는 더 잘할 수 있어.",
                "조금씩 익히면 돼. 다시 도전하자!",
                "으으... 날개에 힘이 다 빠졌어.",
                "잠깐 쉬고 다시 날아 볼까?",
                "처음부터 완벽할 필요는 없잖아!",
                "이번엔 놓쳤지만 다음 기회가 있어.",
                "휴... 이 구역은 조금 더 연습해야겠어.",
                "천천히 박자부터 다시 익혀 보자.",
                "오늘은 여기까지? 다음에 다시 만나자!"
            };break;
        }
        return lines;
    }

    // Only the result presentation combines empty inputs and note misses.
    // The chart tracks the two independently and already applies penalties.
    public static int[] DisplayedJudgments(int perfect,int great,int good,int miss,int emptyClick,int hitCount)
    {
        return new[]{perfect,great,good,miss+emptyClick,hitCount};
    }

    public static string FormatScoreDisplay(int score)
    {
        return Mathf.Clamp(score,0,1000000).ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string RankForScore(int score)
    {
        score = Mathf.Clamp(score, 0, 1000000);
        if (score == 1000000) return "SS";
        if (score >= 900000) return "S";
        if (score >= 800000) return "A";
        if (score >= 700000) return "B";
        if (score >= 600000) return "C";
        return "FAILED";
    }

    public static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
    }

    private void BuildFallbackPanel()
    {
        resultPanel = new GameObject("ResultPanel_Runtime",typeof(RectTransform),typeof(Image));
        resultPanel.layer=gameObject.layer;
        RectTransform screen=resultPanel.GetComponent<RectTransform>();
        screen.SetParent(transform,false);
        screen.anchorMin=Vector2.zero; screen.anchorMax=Vector2.one;
        screen.offsetMin=screen.offsetMax=Vector2.zero;
        Image scrim=resultPanel.GetComponent<Image>();
        scrim.color=new Color32(24,20,35,255);
        scrim.raycastTarget=true;

        RectTransform stage=RuruConsoleUI.Stage(screen,"ResultConsoleStage");
        var paper=RuruConsoleUI.Paper;var muted=new Color32(202,193,219,255);
        var lilac=RuruConsoleUI.Lilac;var center=TextAlignmentOptions.Center;
        resultBackdrop=RuruConsoleUI.Region(stage,"SongArtwork",0,0,1,1).gameObject.AddComponent<Image>();
        resultBackdrop.preserveAspect=true;resultBackdrop.raycastTarget=false;
        RuruConsoleUI.Strip(stage,"ArtworkShade",0,0,1,1,new Color32(19,16,30,216));
        var heading=RuruConsoleUI.Text(stage,"DeviceId","플레이 결과",.055f,.899f,.45f,.958f,34,paper,display:true);
        heading.characterSpacing=2f;
        RuruConsoleUI.Strip(stage,"HeaderRule",.055f,.885f,.945f,.887f,new Color32(192,172,229,130));
        BuildBeatWave(stage);

        // Match the story dialogue surface, drawn in front of the portrait.
        // Its lower edge remains behind the translucent dialogue band.
        var visual=RuruConsoleUI.Region(stage,"PinoMonitor",.065f,.15f,.405f,.86f);
        var portrait=RuruConsoleUI.Region(visual,"PortraitWell",-.055f,.10f,1.055f,1.03f);
        portraitMotion=portrait;portraitRest=portrait.anchoredPosition;
        portraitReveal=portrait.gameObject.AddComponent<CanvasGroup>();
        portraitReveal.blocksRaycasts=false;portraitReveal.interactable=false;
        pinoResultPortrait=portrait.gameObject.AddComponent<Image>();
        pinoResultPortrait.preserveAspect=true;pinoResultPortrait.raycastTarget=false;
        pinoResultPortrait.gameObject.SetActive(false);
        var reactionStrip=RuruConsoleUI.Strip(visual,"ReactionStrip",.02f,.01f,.98f,.18f,RuruDialogueLayout.Surface);
        // Keep the story's flat tinted surface, including its alpha.
        reactionStrip.sprite=null;
        reactionStrip.material=null;
        reactionStrip.color=RuruDialogueLayout.Surface;
        RuruConsoleUI.Strip(visual,"ReactionAccent",.02f,.01f,.025f,.18f,lilac);
        reactionLabel=RuruConsoleUI.Text(visual,"PinoReaction","",.065f,.010f,.935f,.084f,28,RuruDialogueLayout.Cream,TextAlignmentOptions.MidlineLeft);
        reactionLabel.alignment=TextAlignmentOptions.MidlineLeft;
        reactionLabel.enableWordWrapping=true;
        reactionLabel.fontSizeMin=20f;
        reactionLabel.characterSpacing=1f;
        reactionLabel.wordSpacing=3f;
        reactionLabel.lineSpacing=4f;
        reactionLabel.overflowMode=TextOverflowModes.Overflow;

        // One continuous information surface, not nested console cards.
        var stats=RuruConsoleUI.Strip(stage,"ResultStatisticsCard",.435f,.18f,.945f,.86f,new Color32(27,23,41,246)).rectTransform;
        // Put the outcome on the same baseline as the song title, inside
        // the statistics surface rather than floating in the screen header.
        songLabel=RuruConsoleUI.Text(stats,"SongTitle","SONG RESULT",.045f,.885f,.52f,.972f,40,paper);
        songLabel.characterSpacing=.6f;
        var outcome=RuruConsoleUI.Region(stats,"Outcome",.54f,.885f,.955f,.972f);
        outcomeMotion=outcome;outcomeRest=outcome.anchoredPosition;
        outcomeReveal=outcome.gameObject.AddComponent<CanvasGroup>();
        outcomeReveal.blocksRaycasts=false;outcomeReveal.interactable=false;
        outcomeReveal.alpha=0f;
        outcomeEcho=RuruConsoleUI.Strip(outcome,"Echo",.04f,.10f,.96f,.13f,Color.clear);
        outcomeAccent=RuruConsoleUI.Strip(outcome,"Accent",.04f,.04f,.96f,.075f,Color.clear);
        resultLabel=RuruConsoleUI.Text(outcome,"Label","RESULT",.03f,.12f,.97f,.96f,38,paper,TextAlignmentOptions.MidlineRight,true);
        resultLabel.fontStyle=FontStyles.Bold|FontStyles.Italic;
        resultLabel.characterSpacing=.6f;
        resultLabel.fontSizeMin=17f;
        var score=RuruConsoleUI.Region(stats,"ScoreDisplay",.04f,.59f,.96f,.875f);
        var scoreCaption=RuruConsoleUI.Text(score,"ScoreCaption","SCORE",.035f,.76f,.32f,.97f,22,muted,display:true);
        scoreCaption.characterSpacing=4f;
        scoreLabel=RuruConsoleUI.Text(score,"ScoreValue","0",.035f,.16f,.72f,.76f,84,paper,display:true);
        // Keep the count-up and thousands separators live. Denser, heavier
        // numerals are the typographic focus, not a second decorative frame.
        scoreLabel.enableAutoSizing=true;scoreLabel.fontSizeMin=48;scoreLabel.fontSizeMax=84;
        scoreLabel.overflowMode=TextOverflowModes.Truncate;
        scoreLabel.fontStyle=FontStyles.Bold;
        scoreLabel.characterSpacing=-1.5f;
        var rank=RuruConsoleUI.Region(score,"RankBadge",.74f,.12f,.99f,.97f);
        rankReveal=rank.gameObject.AddComponent<CanvasGroup>();
        rankReveal.alpha=0f;rankReveal.blocksRaycasts=false;rankReveal.interactable=false;
        var rankCaption=RuruConsoleUI.Text(rank,"RankCaption","RANK",.04f,.76f,.96f,.97f,21,muted,center,true);
        rankCaption.characterSpacing=4f;
        rankLabel=RuruConsoleUI.Text(rank,"RankValue","-",.02f,.035f,.96f,.76f,118,lilac,center,true);
        rankLabel.fontStyle=FontStyles.Bold|FontStyles.Italic;
        rankLabel.characterSpacing=-2f;
        rankLabel.fontSizeMin=64f;
        var scoreTrack=RuruConsoleUI.Strip(score,"ScoreTrack",.035f,.075f,.71f,.102f,new Color32(103,84,127,255));
        scoreFill=RuruConsoleUI.Strip(scoreTrack.transform,"ScoreFill",0,0,0,1,lilac).rectTransform;
        scoreSweep=RuruConsoleUI.Strip(scoreTrack.transform,"ScoreSweep",0,0,0,1,Color.clear);
        newRecordLabel=RuruConsoleUI.Text(score,"NewRecord","",.35f,.78f,.72f,.97f,20,RuruConsoleUI.Mint,TextAlignmentOptions.MidlineRight,true);
        newRecordLabel.characterSpacing=1f;

        failedOverlay=RuruConsoleUI.Text(stage,"FailedHeading","FAILED",.39f,.845f,.61f,.898f,42,WithAlpha(RankColor("F"),0f),center,true);

        string[] j={"PERFECT","GREAT","GOOD","MISS","HIT"};
        // HIT is a collision counter, not another timing grade.
        Color[] jc={RankColor("SS"),RankColor("C"),RankColor("B"),RankColor("F"),new Color32(243,179,140,255)};
        judgmentValues=new TMP_Text[j.Length];
        for(int i=0;i<j.Length;i++)
        {
            float left=.04f+i*.184f;
            var cell=RuruConsoleUI.Region(stats,"Judgment_"+j[i],left,.355f,left+.174f,.55f);
            RuruConsoleUI.Strip(cell,"JudgmentAccent",.06f,.94f,.94f,.96f,jc[i]);

            var caption=RuruConsoleUI.Text(cell,"Caption",j[i],.07f,.62f,.93f,.93f,22,jc[i],center,true);
            caption.characterSpacing=2f;
            judgmentValues[i]=RuruConsoleUI.Text(cell,"Value","0",.07f,.05f,.93f,.60f,48,paper,center,true);
            judgmentValues[i].fontStyle=FontStyles.Bold;
            judgmentValues[i].characterSpacing=-.5f;
        }
        string[] details={"MAX COMBO","정확도","최고 기록"};
        detailValues=new TMP_Text[details.Length];
        RuruConsoleUI.Strip(stats,"DetailRule",.045f,.32f,.955f,.322f,new Color32(192,172,229,95));
        for(int i=0;i<details.Length;i++)
        {
            float left=.05f+i*.306f;
            // A single three-column record row, centered vertically in the
            // space formerly occupied by two rows of secondary statistics.
            var caption=RuruConsoleUI.Text(stats,"DetailCaption"+i,details[i],left,.202f,left+.285f,.265f,22,muted);
            caption.characterSpacing=i==0?1.5f:.5f;
            detailValues[i]=RuruConsoleUI.Text(stats,"DetailValue"+i,"-",left,.085f,left+.285f,.192f,40,paper,display:true);
            detailValues[i].characterSpacing=.2f;
        }
        var retry=RuruConsoleUI.Key(stage,"ResultRetry","다시 도전",.585f,.08f,.755f,.138f,true,ReloadSong);
        var songs=RuruConsoleUI.Key(stage,"ResultSongSelect","곡 선택",.775f,.08f,.945f,.138f,false,ReturnToSongs);
        resultKeyboardButtons=new[]{retry,songs};
        SetResultActionsEnabled(false);
        resultPanel.SetActive(false);
    }

    private void ReloadSong()
    {
        if (!actionsReady || SceneLoadingTransition.IsLoading)
            return;
        if(resultBeatSource!=null)resultBeatSource.Stop();
        SceneLoadingTransition.Load("Mouse");
    }

    private void ReturnToSongs()
    {
        if (!actionsReady || SceneLoadingTransition.IsLoading)
            return;
        if(resultBeatSource!=null)resultBeatSource.Stop();
        bool loaded = clearedForStory
            ? StoryFlow.Load(StoryTrigger.AfterSongClear, "SongSelectScene", storyChart)
            : SceneLoadingTransition.Load("SongSelectScene");
        if (loaded) MouseModeSongSelection.Choose(null);
    }
}
