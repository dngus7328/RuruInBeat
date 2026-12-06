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
    private RuruResultMusic resultMusic;
    private TMP_Text songLabel;
    private TMP_Text resultLabel, newRecordLabel;
    private CanvasGroup outcomeReveal, portraitReveal;
    private Image outcomeAccent, scoreSweep, outcomePlate;
    private static readonly Color ResultInk=new Color32(36,25,50,255);
    private static readonly Color ResultRule=new Color32(154,103,205,255);
    private static readonly Color RecordInk=new Color32(34,107,82,255);
    private RectTransform outcomeMotion;
    private RectTransform beatWaveRoot;
    private Image[][] beatWaveLines;
    private const int WaveSegments=3;
    private Vector2 outcomeRest;
    private string achievement="CLEAR";
    private Color achievementColor=Color.white;
    private bool fullMotion;
    private TMP_Text scoreLabel;
    private float perfectScoreSweep=-1f;
    private RuruPerfectScoreLayers perfectScoreLayers;
    private static readonly Color PerfectLavender=new Color32(190,164,239,255);
    private static readonly Color PerfectMint=new Color32(211,250,232,255);
    public const float PerfectScoreSweepSeconds=1.10f;
    public const float ResultPresentationStretch=1.65f;
    public static float ResultPresentationElapsed(float realElapsed,bool effects)
        =>Mathf.Max(0f,realElapsed)/(effects?ResultPresentationStretch:1f);
    private TMP_Text rankLabel;
    private Image rankArt, rankHalo;
    private Material rankArtMaterial, rankHaloMaterial;
    private CanvasGroup[] judgmentGroups;
    private TMP_Text[] detailCaptions;
    private TMP_Text[] judgmentValues;
    private TMP_Text[] detailValues;
    private TMP_Text fastLabel,lateLabel;
    private RectTransform scoreFill;
    private TMP_Text reactionLabel;
    private Image pinoResultPortrait, reactionStrip;
    private Image resultBackdrop;
    private CanvasGroup rankReveal;
    private TMP_Text failedOverlay;
    private RectTransform portraitMotion;
    private Vector2 portraitRest;
    private Vector2 portraitBaseAnchorMin, portraitBaseAnchorMax;
    private int finalScore;
    private string finalRank;
    private float revealStart = -1f;
    private bool revealComplete;
    private bool actionsReady;
    private int unlockAfterFrame;
    private const float ScoreRevealSeconds = 1.35f;
    public const float PerfectScoreHoldSeconds=.18f;
    public const float PerfectScoreLandingSeconds=.22f;
    private const float ScoreIntroSeconds = .20f;
    private const float RankBreathSeconds = .18f;
    private const float PortraitSlideSeconds = .32f;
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
        if(resultMusic!=null)resultMusic.StopMusic();
        if(perfectScoreLayers!=null)perfectScoreLayers.Release();
        ReleaseRankMaterial(rankArtMaterial);
        ReleaseRankMaterial(rankHaloMaterial);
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
        if(revealStart<0f)
        {
            revealStart=Time.unscaledTime;
        }
        float elapsed=ResultPresentationElapsed(Time.unscaledTime-revealStart,fullMotion);
        if(!revealComplete)
        {
            bool skip=Application.isFocused &&
                (Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1)||
                 RuruDialogueTools.SubmitPressed()||Input.GetKeyDown(KeyCode.Escape));
            if(skip)
            {
                CompleteReveal();
                return; // Never interpret the same input as a result action.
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
            bool held=Input.GetMouseButton(0)||Input.GetMouseButton(1)||
                Input.GetKey(KeyCode.Return)||Input.GetKey(KeyCode.KeypadEnter)||
                Input.GetKey(KeyCode.Space)||Input.GetKey(KeyCode.Escape);
            if(!TryUnlockResultActions(Time.frameCount,held))
                return;
        }
        if(portraitMotion!=null)
            portraitMotion.anchoredPosition=portraitRest+Vector2.up*
                (fullMotion?Mathf.Sin(Mathf.Max(0f,elapsed-RevealDuration())*2f*Mathf.PI/3f)*3f:0f);
        if(!Application.isFocused)return;
        if(Input.GetKeyDown(KeyCode.Escape)){ReturnToSongs();return;}
        RuruDialogueTools.NavigateButtons(resultKeyboardButtons,ref resultKeyboardIndex);
    }

    // Music starts with the final score fill, including the million-point hold,
    // but does not wait for the subsequent landing, rank or record animation.
    public static float ResultMusicStartTime(int score,bool effects)
        =>!effects?.12f:ScoreIntroSeconds+(score>0?
            ScoreRevealSeconds+(score==1000000?PerfectScoreHoldSeconds:0f):0f);

    private float ScoreDuration(int score)=>ResultMusicStartTime(score,fullMotion)+
        (fullMotion&&score==1000000?PerfectScoreLandingSeconds:0f);
    private float RankStart()=>ScoreDuration(finalScore)+(fullMotion?RankBreathSeconds:0f);
    private float JudgmentStart()=>RankStart()+RankDuration()+(fullMotion?.07f:0f);
    private float DetailStart()=>JudgmentStart()+(fullMotion?.68f:0f);

    public static int ScoreAtRevealTime(int score,float elapsed)
    {
        int target=Mathf.Clamp(score,0,1000000);
        if(target==1000000&&elapsed>=ScoreRevealSeconds)
            return elapsed<ScoreRevealSeconds+PerfectScoreHoldSeconds?999999:1000000;
        if(target==0||elapsed>=ScoreRevealSeconds)return target;
        float t=Mathf.Clamp01(elapsed/ScoreRevealSeconds);
        // Cubic ease-out, integer display only.
        return Mathf.Clamp(Mathf.RoundToInt(target*(1f-Mathf.Pow(1f-t,3f))),0,target==1000000?999999:target);
    }

    // Presentation only: the six-digit near-perfect score takes a brief
    // breath, then the seven-digit score lands before the rank appears.
    public static float PerfectScoreLandingScale(int score,float countElapsed,bool effects)
    {
        if(!effects||score!=1000000||countElapsed<ScoreRevealSeconds)return 1f;
        float t=countElapsed-ScoreRevealSeconds;
        if(t<PerfectScoreHoldSeconds)
            return Mathf.Lerp(1f,.975f,Ease(t/PerfectScoreHoldSeconds));
        float p=Mathf.Clamp01((t-PerfectScoreHoldSeconds)/PerfectScoreLandingSeconds);
        if(p>=1f)return 1f;
        const float impact=.48f;
        return p<impact?Mathf.Lerp(1.075f,.99f,1f-Mathf.Pow(1f-p/impact,3f)):
            Mathf.Lerp(.99f,1f,Ease((p-impact)/(1f-impact)));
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

    public const float RankLandingProgress=.42f;

    public static float RankLandingWeight(string rank)
        =>rank=="SS"?1f:rank=="S"?.72f:rank=="A"?.40f:0f;

    public static float RankRevealScale(string rank,float progress)
    {
        float t=Mathf.Clamp01(progress);
        if(rank=="F")return Mathf.Lerp(.94f,1f,Ease(t));
        float weight=RankLandingWeight(rank);
        if(weight<=0f)return Mathf.Lerp(.97f,1f,Ease(t));
        float from=1f+.28f*weight;
        float compressed=1f-.065f*weight;
        float rebound=1f+.025f*weight;
        // Accelerate into the contact frame, then one small damped rebound.
        if(t<RankLandingProgress)
        {
            float q=t/RankLandingProgress;
            return Mathf.Lerp(from,compressed,q*q);
        }
        float u=(t-RankLandingProgress)/(1f-RankLandingProgress);
        return u<.38f?Mathf.Lerp(compressed,rebound,Ease(u/.38f)):
            Mathf.Lerp(rebound,1f,Ease((u-.38f)/.62f));
    }

    public static Vector2 RankLandingOffset(string rank,float progress)
    {
        float weight=RankLandingWeight(rank);
        float t=Mathf.Clamp01(progress);
        if(t<RankLandingProgress)
        {
            float q=t/RankLandingProgress;
            return Vector2.up*(18f*weight*(1f-q*q));
        }
        float u=(t-RankLandingProgress)/(1f-RankLandingProgress);
        // Short recoil, never a repeated shake of the whole result screen.
        return Vector2.down*(4f*weight*Mathf.Sin(Mathf.PI*u)*(1f-u));
    }

    public static float RankLandingPulse(string rank,float progress)
    {
        if(progress<RankLandingProgress||progress>=1f)return 0f;
        float u=(progress-RankLandingProgress)/(1f-RankLandingProgress);
        return RankLandingWeight(rank)*Mathf.Pow(1f-u,2.2f);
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

    private void BuildBeatWave(RectTransform outcome)
    {
        // A beat belongs to the achievement, not the screen's header rule.
        // Each pulse uses a spreading underline and two short edge accents.
        beatWaveRoot=RuruConsoleUI.Region(outcome,"BeatResonance",0,0,1,1);
        beatWaveLines=new Image[2][];
        for(int wave=0;wave<2;wave++)
        {
            beatWaveLines[wave]=new Image[WaveSegments];
            for(int i=0;i<WaveSegments;i++)
            {
                var go=new GameObject("Impact"+wave+"_"+i,typeof(RectTransform),typeof(Image));
                go.layer=outcome.gameObject.layer;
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

    // Normalized extent, shared by both beat pulses; bounded within Outcome.
    public static float ResultImpactExtent(float progress)
    {
        return Mathf.Lerp(.12f,.44f,1f-Mathf.Pow(1f-Mathf.Clamp01(progress),3f));
    }

    private void ApplyBeatWave(float seconds)
    {
        if(beatWaveLines==null||beatWaveRoot==null)return;
        float width=beatWaveRoot.rect.width,height=beatWaveRoot.rect.height;
        float duration=AchievementDuration(achievement);
        bool combo=achievement=="ALL PERFECT!"||achievement=="PERFECT COMBO!"||achievement=="FULL COMBO!";
        for(int w=0;w<beatWaveLines.Length;w++)
        {
            float age=seconds-ResultBeatOffset(achievement,w);
            float life=Mathf.Min(.28f,duration-ResultBeatOffset(achievement,w));
            bool visible=fullMotion&&combo&&w<ResultBeatCount(achievement)&&age>0f&&age<life&&width>0f&&height>0f;
            foreach(var line in beatWaveLines[w])line.enabled=visible;
            if(!visible)continue;
            float t=Mathf.Clamp01(age/life);
            float extent=ResultImpactExtent(t)*width;
            float opacity=BeatStrength(achievement)*Mathf.Min(1f,t/.14f)*Mathf.Pow(1f-t,1.6f);
            Color tint=WaveColor(w);
            // The existing achievement underline is the source. Keep all
            // transient geometry inside its own row, below the readable text.
            var bar=beatWaveLines[w][0];
            bar.rectTransform.anchoredPosition=new Vector2(0f,-height*.4425f);
            bar.rectTransform.sizeDelta=new Vector2(extent*2f,Mathf.Max(1f,height*Mathf.Lerp(.07f,.025f,t)));
            bar.color=WithAlpha(tint,opacity*.95f);
            for(int i=1;i<WaveSegments;i++)
            {
                float sign=i==1?-1f:1f;
                var dash=beatWaveLines[w][i];
                float length=Mathf.Min(width*.025f,height*.19f)*Mathf.Lerp(1f,.45f,t);
                dash.rectTransform.anchoredPosition=new Vector2(sign*extent,-height*Mathf.Lerp(.28f,.14f,t));
                dash.rectTransform.sizeDelta=new Vector2(length,Mathf.Max(1f,height*.045f));
                dash.rectTransform.localRotation=Quaternion.Euler(0,0,sign*38f);
                dash.color=WithAlpha(tint,opacity*.70f);
            }
        }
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
    private float OutcomeStart()=>RankStart()+(fullMotion&&achievement!="FAILED"?RankDuration()+.05f:RankDuration()*.65f);
    // The score reward follows the stamp and Pino's entrance, not the count-up.
    public static float PerfectScoreSweepStart(float rankStart,float rankDuration,float portraitDuration,bool effects)
        =>rankStart+Mathf.Max(rankDuration,portraitDuration)+(effects?.115f:0f);

    private float PerfectScoreStart()=>PerfectScoreSweepStart(RankStart(),RankDuration(),
        fullMotion?PortraitSlideSeconds:0f,fullMotion);

    private float MainRevealDuration()=>Mathf.Max(
        finalScore==1000000?PerfectScoreStart()+(fullMotion?PerfectScoreSweepSeconds:0f):PortraitSlideSeconds,
        Mathf.Max(DetailStart()+(fullMotion?.24f:.12f),OutcomeStart()+OutcomeDuration()));

    // The saved new-best decision is already captured in the label text.
    // Keep the reward outside the outcome animation and append its own
    // interval only when a real new record exists.
    private bool HasNewRecord()=>newRecordLabel!=null&&!string.IsNullOrEmpty(newRecordLabel.text);
    private float NewRecordStart()=>MainRevealDuration()+(fullMotion?.16f:0f);
    private float NewRecordDuration()=>fullMotion?.28f:.08f;
    private float RevealDuration()=>HasNewRecord()?NewRecordStart()+NewRecordDuration():MainRevealDuration();

    private void ApplyNewRecord(float elapsed)
    {
        if(newRecordLabel==null)return;
        bool show=HasNewRecord();
        float p=show?Mathf.Clamp01((elapsed-NewRecordStart())/NewRecordDuration()):0f;
        newRecordLabel.color=WithAlpha(RecordInk,Ease(p));
        float scale=1f;
        if(show&&fullMotion&&p>0f&&p<1f)
            scale=p<.45f?Mathf.Lerp(.96f,1.045f,Ease(p/.45f)):
                Mathf.Lerp(1.045f,1f,Ease((p-.45f)/.55f));
        newRecordLabel.rectTransform.localScale=Vector3.one*scale;
    }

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

    // The center failure notice is a transient reveal, not a second
    // permanent status. Cross the handoff at zero alpha to keep one message.
    public static float FailedHeadingAlpha(bool failed,bool motion,float rankProgress,float outcomeProgress)
        => failed&&motion ? Ease(rankProgress*3f)*(1f-Ease(outcomeProgress/.22f)) : 0f;

    public static float OutcomeCaptionAlpha(bool failed,bool motion,float outcomeProgress)
        => failed&&motion ? Ease((outcomeProgress-.22f)/.78f) : Ease(outcomeProgress*2.8f);

    private void ApplyReveal(float elapsed)
    {
        int shown=fullMotion?ScoreAtRevealTime(finalScore,elapsed-ScoreIntroSeconds):
            (elapsed>=.12f?finalScore:Mathf.RoundToInt(finalScore*Ease(elapsed/.12f)));
        if(scoreLabel!=null)
        {
            scoreLabel.text=FormatScoreDisplay(shown);
            float landing=PerfectScoreLandingScale(finalScore,elapsed-ScoreIntroSeconds,fullMotion);
            scoreLabel.rectTransform.localScale=new Vector3(landing,landing,1f);
            float phase=PerfectScoreSweepProgress(finalScore,shown,elapsed-PerfectScoreStart(),fullMotion);
            if(!Mathf.Approximately(phase,perfectScoreSweep))
            {
                perfectScoreSweep=phase;
                if(perfectScoreLayers!=null)perfectScoreLayers.SetPhase(phase);
            }
        }
        if(scoreFill!=null)scoreFill.anchorMax=new Vector2(shown/1000000f,1f);
        // CompleteReveal also applies this final frame when the player skips.
        // StartMusic is idempotent for each prepared result.
        if(resultMusic!=null&&shown==finalScore&&elapsed>=ResultMusicStartTime(finalScore,fullMotion))
            resultMusic.StartMusic();
        float rankTime=elapsed-RankStart();
        float p=Mathf.Clamp01(rankTime/RankDuration());
        // Rank, Pino and her reaction share the same reveal clock.
        float rankAlpha=rankTime<0f?0f:Ease(p*6f);
        float beatTime=elapsed-OutcomeStart();
        float q=Mathf.Clamp01(beatTime/OutcomeDuration());
        float beat=fullMotion?ResultBeatPulse(achievement,beatTime):0f;
        ApplyBeatWave(beatTime);
        if(rankReveal!=null)
        {
            rankReveal.alpha=rankAlpha;
            rankReveal.transform.localScale=Vector3.one;
            ApplyRankStamp(rankTime,p);
        }
        bool failedOutcome=achievement=="FAILED";
        if(outcomeReveal!=null)outcomeReveal.alpha=OutcomeCaptionAlpha(failedOutcome,fullMotion,q);
        if(outcomeMotion!=null)
        {
            outcomeMotion.anchoredPosition=outcomeRest+(fullMotion?AchievementOffset(achievement,q):Vector2.zero);
            outcomeMotion.localScale=Vector3.one*(1f+.035f*beat);
        }
        float details=Ease((elapsed-DetailStart())/(fullMotion?.18f:.08f));
        ApplyNewRecord(elapsed);
        if(judgmentGroups!=null)for(int i=0;i<judgmentGroups.Length;i++)
        {
            float progress=Mathf.Clamp01((elapsed-JudgmentStart()-(fullMotion?Mathf.Min(i,5)*.11f:0f))/(fullMotion?.20f:.08f));
            judgmentGroups[i].alpha=Ease(progress);
            // Pop only the non-interactive numbers, not the seven-column band.
            TMP_Text number=i<5&&judgmentValues!=null?judgmentValues[i]:i==5?fastLabel:lateLabel;
            if(number!=null)
                number.rectTransform.localScale=Vector3.one*(fullMotion?
                    Mathf.LerpUnclamped(.92f,1f,RuruMenuMotion.LandingProgress(progress,.28f)):1f);
        }
        if(detailCaptions!=null)foreach(var caption in detailCaptions)if(caption!=null)caption.color=WithAlpha(caption.color,details);
        if(detailValues!=null)foreach(var value in detailValues)if(value!=null)value.color=WithAlpha(value.color,details);
        bool combo=achievement=="FULL COMBO!"||achievement=="PERFECT COMBO!"||achievement=="ALL PERFECT!";
        if(outcomeAccent!=null)
        {
            outcomeAccent.rectTransform.anchorMin=new Vector2(fullMotion?Mathf.Lerp(.96f,.04f,Ease(q)):.04f,.04f);
            outcomeAccent.color=WithAlpha(achievementColor,combo?Ease(q)*.9f:0f);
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
            scoreFill.GetComponent<Image>().color=Color.Lerp(PrintedScoreColor("A"),Color.Lerp(ResultScoreColor(),achievementColor,beat*.20f),Ease(p*3f));
        if(failedOverlay!=null)
            failedOverlay.color=WithAlpha(failedOverlay.color,FailedHeadingAlpha(failedOutcome,fullMotion,p,q));
        if(portraitMotion!=null)
        {
            float t=Mathf.Clamp01(rankTime/PortraitSlideSeconds);
            Vector2 response=PortraitReactionOffset(finalRank,p);
            response+=(achievement=="FAILED"?Vector2.down:Vector2.up)*(14f*beat);
            portraitMotion.anchoredPosition=portraitRest+(fullMotion?
                Vector2.left*(110f*Mathf.Pow(1f-t,3f))+response:Vector2.zero);
        }
        ApplyPinoRevealAlpha(rankAlpha);
    }

    private void ApplyPinoRevealAlpha(float alpha)
    {
        if(portraitReveal!=null)portraitReveal.alpha=alpha;
        if(reactionStrip!=null)reactionStrip.color=WithAlpha(reactionStrip.color,alpha);
        if(reactionLabel!=null)reactionLabel.color=WithAlpha(reactionLabel.color,alpha);
    }

    private void ApplyTimingVisibility(bool enabled)
    {
        if(judgmentGroups==null||judgmentGroups.Length!=7)return;
        const float bandLeft=.047f,gap=.009f,pairGap=.018f;
        float width=(1f-bandLeft-5f*gap-pairGap)/7f;
        for(int i=0;i<judgmentGroups.Length;i++)
        {
            var cell=(RectTransform)judgmentGroups[i].transform;
            cell.gameObject.SetActive(enabled||i<5);
            if(!enabled&&i>=5)continue;
            float left=enabled?bandLeft+i*(width+gap)+(i>=5?pairGap-gap:0f):bandLeft+i*.193f;
            cell.anchorMin=new Vector2(left,.253f);
            cell.anchorMax=new Vector2(left+(enabled?width:.181f),.45f);
        }
    }

    private void SetTimingSummary(int fast,int late)
    {
        if(fastLabel!=null)fastLabel.text=Mathf.Max(0,fast).ToString("N0");
        if(lateLabel!=null)lateLabel.text=Mathf.Max(0,late).ToString("N0");
    }

    private static Color WithAlpha(Color c,float alpha){c.a=alpha;return c;}

    private void SetResultActionsEnabled(bool enabled)
    {
        if(resultKeyboardButtons==null)return;
        foreach(var button in resultKeyboardButtons)
            if(button!=null)button.interactable=enabled;
    }

    // Only a held skip input can move the deadline. Extending it while
    // merely waiting for the next frame makes the result menu deadlock.
    private bool TryUnlockResultActions(int frame,bool held)
    {
        if(!revealComplete)return false;
        if(actionsReady)return true;
        if(held)
        {
            unlockAfterFrame=frame+1;
            return false;
        }
        if(frame<=unlockAfterFrame)return false;
        SetResultActionsEnabled(true);
        actionsReady=true;
        return true;
    }

    private void CompleteReveal()
    {
        ApplyReveal(RevealDuration()+.001f);
        if(rankReveal!=null){rankReveal.alpha=1f;rankReveal.transform.localScale=Vector3.one;}
        if(portraitMotion!=null)portraitMotion.anchoredPosition=portraitRest;
        ApplyPinoRevealAlpha(1f);
        if(outcomeReveal!=null)outcomeReveal.alpha=1f;
        if(outcomeMotion!=null){outcomeMotion.anchoredPosition=outcomeRest;outcomeMotion.localScale=Vector3.one;}
        ApplyBeatWave(-1f);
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
        int unlockedBefore=RuruSfx.UnlockedCount();
        bool newBest = !failed && save != null &&
            save.RecordClearedSong(songId, score, chartPlayer.MaxCombo);
        if(!failed)RuruSfx.CheckUnlock(unlockedBefore);
        int bestScore = save != null ? save.GetBestScore(songId) : score;

        PresentResult(selection,score,failed,newBest,bestScore,hitCount,
            perfect,great,good,miss,chartPlayer.MaxCombo,chartPlayer.EmptyClickCount,chartPlayer.AccuracyPercent,chartPlayer.TotalJudgementCount,
            chartPlayer.FastCount,chartPlayer.LateCount);

        RuruSfx.StopCombat();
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
        int hitCount,int perfect,int great,int good,int miss,int maxCombo,int emptyClick,float accuracy,int totalJudgements,
        int fast,int late)
    {
        if (songLabel != null)
            songLabel.text = selection != null
                ? MouseModeSongSelection.DisplayTitle(selection) : "SONG RESULT";
        if(songLabel!=null)RuruConsoleUI.EnsureGlyphs(songLabel.font,songLabel.text);
        if(resultMusic!=null)resultMusic.Prepare(failed);
        achievement=AchievementForResult(failed,totalJudgements,perfect,great,good,miss,emptyClick,hitCount,maxCombo);
        achievementColor=AchievementColor(achievement);
        ApplyBeatWave(-1f);
        if(outcomeMotion!=null)outcomeMotion.localScale=Vector3.one;
        if(resultLabel!=null){resultLabel.text=achievement;resultLabel.enableVertexGradient=false;resultLabel.color=new Color32(252,242,239,255);}
        if(outcomePlate!=null)outcomePlate.color=PrintedOutcomeColor(achievement);
        if(newRecordLabel!=null)
        {
            newRecordLabel.text=!failed&&newBest?"NEW RECORD!":string.Empty;
            newRecordLabel.color=WithAlpha(RecordInk,0f);
            newRecordLabel.rectTransform.localScale=Vector3.one;
        }
        var settings=SaveManager.Instance;
        fullMotion=settings==null||settings.Data==null||settings.Data.effectDisplay;
        if(outcomeReveal!=null)outcomeReveal.alpha=0f;
        ApplyPinoRevealAlpha(0f);
        if(outcomeAccent!=null)outcomeAccent.color=WithAlpha(achievementColor,0f);
        if(scoreSweep!=null)scoreSweep.color=WithAlpha(RuruConsoleUI.Paper,0f);
        finalScore=score;
        finalRank=failed?"F":RankForScore(score);
        if(reactionLabel!=null)
        {
            string reaction=RuruLocale.Translate(ReactionForRank(finalRank));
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
            ApplyResultPortraitPlacement(finalRank);
            pinoResultPortrait.gameObject.SetActive(portrait!=null);
        }
        perfectScoreSweep=-1f;
        if(perfectScoreLayers!=null)perfectScoreLayers.SetPhase(-1f);
        if(scoreLabel!=null){scoreLabel.rectTransform.localScale=Vector3.one;scoreLabel.color=ResultInk;scoreLabel.text=FormatScoreDisplay(0);scoreLabel.ForceMeshUpdate();}
        if(rankLabel!=null)
        {
            rankLabel.text=finalRank;
            rankLabel.enableVertexGradient=false;
            rankLabel.color=PrintedRankColor(finalRank);
        }
        ConfigureRankStamp(failed);
        if(rankReveal!=null){rankReveal.alpha=0f;rankReveal.transform.localScale=Vector3.one;}
        if(failedOverlay!=null)failedOverlay.color=WithAlpha(RankColor("F"),0f);
        revealStart=-1f;
        revealComplete=false;
        actionsReady=false;
        SetResultActionsEnabled(false);
        if(judgmentGroups!=null)foreach(var group in judgmentGroups)group.alpha=0f;
        if(detailCaptions!=null)foreach(var caption in detailCaptions)caption.color=WithAlpha(caption.color,0f);
        if(detailValues!=null)foreach(var value in detailValues)value.color=WithAlpha(value.color,0f);
        ApplyTimingVisibility(SaveManager.FastLateDisplayEnabled);
        SetTimingSummary(fast,late);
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
            scoreFill.GetComponent<Image>().color=PrintedScoreColor("A");
        }

    }

#if UNITY_EDITOR
    public bool EditorQAResultVisible => finished && resultPanel!=null && resultPanel.activeInHierarchy;
    public string EditorQAResultStatus => "결과 검수 · "+achievement+" · "+finalRank+" · "+finalScore.ToString("N0")+"점";

    // Preview uses the exact same presenter and reveal animation without
    // invoking Finish or RecordClearedSong. These are synthetic QA values.
    // [PERFECT, GREAT, GOOD, HIT], all samples have no MISS/empty clicks.
    public static int[] EditorQAAchievementCounts(int count,int mode)
    {
        count=Mathf.Max(1,count);
        int great=mode==1?Mathf.Clamp(Mathf.RoundToInt(count*.30f),1,count):0;
        return new[]{count-great,great,0,mode==2?1:0};
    }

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
        if(sampleAchievement>=1&&sampleAchievement<=3)
        {
            int[] sample=EditorQAAchievementCounts(count,sampleAchievement);
            perfect=sample[0];great=sample[1];good=sample[2];hitCount=sample[3];
        }
        int miss=count-perfect-great-good;
        int maxCombo=miss==0?count:Mathf.Max(0,perfect/2);
        float earned=perfect+.8f*great+.5f*good;
        float accuracy=earned*100f/count;
        int score=MouseModeBulletDirector.CalculateBattleScore(Mathf.RoundToInt(1000000f*earned/count),hitCount);
        failed=failed||score<600000;
        PresentResult(selection,score,failed,newBest&&!failed,newBest&&!failed?score:Mathf.Max(score,900000),
            hitCount,perfect,great,good,miss,maxCombo,0,accuracy,count,0,0);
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
        if (score >= 950000) return "SS";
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

    // Presentation-only colors on the light print surface. Keep the
    // original RankColor / achievement timing APIs for other screens.
    private static Color PrintedRankColor(string rank)
    {
        switch(rank)
        {
            case "SS":return new Color32(153,103,15,255);
            case "S":return new Color32(192,37,105,255);
            case "A":return new Color32(143,77,199,255);
            case "B":return new Color32(51,105,171,255);
            case "C":return new Color32(36,126,101,255);
            default:return new Color32(187,49,79,255);
        }
    }

    public static Color ScoreTierColor(int score)
        => score>=1000000?(Color)new Color32(192,172,229,255):
            score>=950000?(Color)new Color32(243,209,140,255):Color.clear;

    public static float PerfectScoreSweepProgress(int final,int shown,float elapsedAfterEntrance,bool effects)
        =>final!=1000000||shown!=1000000||elapsedAfterEntrance<0f?-1f:
            effects?Mathf.Clamp01(elapsedAfterEntrance/PerfectScoreSweepSeconds):1f;

    // Reference palette and seam; used by the native layered renderer.
    public static Color PerfectScoreVertexColor(float phase,float x,float y)
    {
        if(phase<0f)return ResultInk;
        Color rank=y>=RuruPerfectScoreLayers.SeamHeight(.5f)?PerfectLavender:PerfectMint;
        if(phase>=1f)return rank;
        float distance=Mathf.Lerp(-.12f,1.12f,Mathf.Clamp01(phase))-Mathf.Clamp01(x);
        return distance>=0f?rank:ResultInk;
    }

    private Color ResultScoreColor()
        => finalRank=="SS"&&finalScore>=1000000?(Color)new Color32(159,120,217,255):PrintedScoreColor(finalRank);

    private static void ReleaseRankMaterial(Material material)
    {
        if(material==null)return;
        if(Application.isPlaying)Destroy(material);else DestroyImmediate(material);
    }

    private void ConfigureRankStamp(bool failed)
    {
        if(rankArt==null||rankHalo==null)return;
        var theme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        var sprite=!failed&&theme!=null?theme.GetSongSelectRank(finalScore):null;
        rankArt.sprite=sprite;rankArt.enabled=sprite!=null;
        rankHalo.sprite=sprite;rankHalo.enabled=false;
        if(rankLabel!=null)rankLabel.enabled=sprite==null;
        if(!failed&&sprite==null)Debug.LogError("Missing original result rank sticker: "+finalRank);
        var baseMaterial=Resources.Load<Material>("RuruArt/UI/RankSticker");
        var shader=baseMaterial!=null?baseMaterial.shader:Shader.Find("Ruru/UI/RankSticker");
        if(shader==null||sprite==null)return;
        if(rankArtMaterial==null)rankArtMaterial=new Material(shader);
        if(rankHaloMaterial==null)rankHaloMaterial=new Material(shader);
        rankArt.material=rankArtMaterial;
        rankHalo.material=rankHaloMaterial;
        var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
        rankArtMaterial.SetVector("_SpriteUV",uv);
        rankArtMaterial.SetFloat("_StampEnergy",0);
        rankHaloMaterial.SetVector("_SpriteUV",uv);
        rankHaloMaterial.SetFloat("_AuraMode",1);
        rankHaloMaterial.SetFloat("_AuraEnergy",0);
        rankHaloMaterial.SetColor("_AuraTint",finalRank=="SS"?ScoreTierColor(finalScore):RankColor(finalRank));
    }

    private void ApplyRankStamp(float time,float progress)
    {
        if(rankArt==null||rankHalo==null)return;
        float scale=fullMotion?RankRevealScale(finalRank,progress):1f;
        Vector2 offset=fullMotion?RankLandingOffset(finalRank,progress):Vector2.zero;
        rankArt.rectTransform.localScale=Vector3.one*scale;
        rankArt.rectTransform.anchoredPosition=offset;
        if(rankLabel!=null&&rankLabel.enabled)rankLabel.rectTransform.localScale=Vector3.one*scale;
        // The halo follows the sticker and expands from the exact contact
        // frame. Only this local effect moves; all authored regions stay fixed.
        float after=progress-RankLandingProgress;
        float u=Mathf.Clamp01(after/(1f-RankLandingProgress));
        float strength=fullMotion&&time>=0&&after>=0&&progress<1?RankLandingWeight(finalRank):0f;
        float pulse=fullMotion&&time>=0?RankLandingPulse(finalRank,progress):0f;
        float sheen=strength*Mathf.Sin(u*Mathf.PI);
        rankHalo.rectTransform.anchoredPosition=offset;
        rankHalo.rectTransform.localScale=Vector3.one*(scale*(1f+.09f*strength*Ease(u)));
        if(rankArtMaterial!=null)
        {
            rankArtMaterial.SetFloat("_StampEnergy",sheen);
            rankArtMaterial.SetFloat("_StampSweep",Mathf.Lerp(-.10f,1.48f,u));
        }
        rankHalo.enabled=rankArt.enabled&&rankHaloMaterial!=null&&pulse>.001f;
        if(rankHaloMaterial!=null)
        {
            rankHaloMaterial.SetFloat("_AuraEnergy",pulse*.85f);
            if(finalRank=="SS"&&finalScore>=1000000)
                rankHaloMaterial.SetColor("_AuraTint",Color.Lerp(ScoreTierColor(finalScore),new Color32(168,235,213,255),u));
        }
    }

    private static Color PrintedScoreColor(string rank)
        => rank=="SS"?new Color32(212,157,57,255):rank=="F"?new Color32(211,69,102,255):new Color32(244,72,157,255);

    private static Color PrintedOutcomeColor(string outcome)
    {
        switch(outcome)
        {
            case "ALL PERFECT!":return new Color32(68,91,123,255);
            case "PERFECT COMBO!":return new Color32(112,58,126,255);
            case "FULL COMBO!":return new Color32(35,109,90,255);
            case "FAILED":return new Color32(166,44,74,255);
            default:return new Color32(194,35,113,255);
        }
    }

    private static Image ResultArt(Transform parent,string name,string asset,
        float l,float b,float r,float t,Color tint)
    {
        var image=RuruConsoleUI.Frame(parent,name,l,b,r,t,
            Resources.Load<Sprite>("RuruArt/UI/Result/"+asset));
        image.type=Image.Type.Simple;
        image.color=tint;
        image.raycastTarget=false;
        if(image.sprite==null)Debug.LogError("Missing result UI sprite: "+asset);
        return image;
    }

    private static TMP_Text PrintText(Transform parent,string name,string value,
        float l,float b,float r,float t,float size,Color color,
        TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft,bool italic=false)
    {
        var label=RuruConsoleUI.Text(parent,name,value,l,b,r,t,size,color,align,true);
        ApplyPrintedType(label,italic);
        label.characterSpacing=0;
        label.fontSizeMin=Mathf.Min(22,size);
        label.overflowMode=TextOverflowModes.Overflow;
        return label;
    }

    private static void ApplyPrintedType(TMP_Text label,bool italic=false)
    {
        // The actual Paperlogy-7Bold atlas already has bold glyphs.
        // No synthetic bold or dark blur on the cream information surface.
        label.fontStyle=italic?FontStyles.Italic:FontStyles.Normal;
        label.fontWeight=FontWeight.Regular;
        label.enableVertexGradient=false;
        var material=label.fontMaterial;
        if(material!=null)
        {
            if(material.HasProperty("_OutlineWidth"))material.SetFloat("_OutlineWidth",0);
            if(material.HasProperty("_FaceDilate"))material.SetFloat("_FaceDilate",0);
            material.DisableKeyword("OUTLINE_ON");
            material.DisableKeyword("UNDERLAY_ON");
            material.DisableKeyword("UNDERLAY_INNER");
            material.DisableKeyword("GLOW_ON");
        }
        label.UpdateMeshPadding();
        label.SetMaterialDirty();
    }

    private Button ResultAction(Transform stage,string name,string text,
        float l,float r,bool primary,UnityEngine.Events.UnityAction action)
    {
        var button=RuruConsoleUI.Key(stage,name,text,l,.064f,r,.158f,primary,action);
        var image=button.targetGraphic as Image;
        if(image!=null)
        {
            image.sprite=Resources.Load<Sprite>("RuruArt/UI/Result/"+(primary?"05_Retry":"06_SongSelect"));
            image.type=Image.Type.Simple;
            image.color=Color.white;
        }
        var label=button.transform.Find("Caption")?.GetComponent<TMP_Text>();
        if(label!=null)
        {
            label.rectTransform.anchorMin=new Vector2(.16f,.21f);
            label.rectTransform.anchorMax=new Vector2(.85f,.94f);
            label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
            label.color=ResultInk;
            ApplyPrintedType(label);
            label.fontSizeMin=24;
            label.fontSizeMax=38;
            label.fontSize=38;
            label.overflowMode=TextOverflowModes.Overflow;
        }
        return button;
    }

    // S and A have an intentionally truncated lower silhouette in the
    // supplied 544x544 artwork. Keep the original sprite and its scale;
    // tuck only those two cut edges behind the existing foreground plate.
    public static float ResultPortraitVerticalOffset(string rank)
        => rank=="S"||rank=="A"?-.055f:0f;

    private void ApplyResultPortraitPlacement(string rank)
    {
        if(portraitMotion==null)return;
        Vector2 shift=Vector2.up*ResultPortraitVerticalOffset(rank);
        portraitMotion.anchorMin=portraitBaseAnchorMin+shift;
        portraitMotion.anchorMax=portraitBaseAnchorMax+shift;
        portraitMotion.anchoredPosition=portraitRest;
    }

    private void BuildFallbackPanel()
    {
        resultPanel = new GameObject("ResultPanel_Runtime",typeof(RectTransform),typeof(Image));
        resultPanel.layer=gameObject.layer;
        resultMusic=resultPanel.AddComponent<RuruResultMusic>();
        RectTransform screen=resultPanel.GetComponent<RectTransform>();
        screen.SetParent(transform,false);
        screen.anchorMin=Vector2.zero; screen.anchorMax=Vector2.one;
        screen.offsetMin=screen.offsetMax=Vector2.zero;
        Image scrim=resultPanel.GetComponent<Image>();
        scrim.color=new Color32(24,20,35,255);
        scrim.raycastTarget=true;

        RectTransform stage=RuruConsoleUI.Stage(screen,"ResultConsoleStage");
        var ink=ResultInk;var paper=new Color32(252,242,239,255);
        var center=TextAlignmentOptions.Center;
        resultBackdrop=RuruConsoleUI.Region(stage,"SongArtwork",0,0,1,1).gameObject.AddComponent<Image>();
        resultBackdrop.preserveAspect=true;resultBackdrop.raycastTarget=false;
        RuruConsoleUI.Strip(stage,"ArtworkShade",0,0,1,1,new Color32(32,20,48,166));
        ResultArt(stage,"InformationSurface","01_InformationSurface",0,0,1,1,Color.white);
        ResultArt(stage,"HeaderArtwork","02_Header",0,1f-146f/1080f,1,1,Color.white);
        ResultArt(stage,"FooterArtwork","03_Footer",0,0,1,67f/1080f,Color.white);
        PrintText(stage,"DeviceId","RESULT",.061f,.923f,.24f,.987f,58,ink,center,true);

        // Original rank-specific Pino assets are still selected by PresentResult.
        // This only changes their display well and the UI in front of them.
        var visual=RuruConsoleUI.Region(stage,"PinoMonitor",.022f,.060f,.412f,.87f);
        var portrait=RuruConsoleUI.Region(visual,"PortraitWell",-.035f,.11f,1.005f,1.02f);
        portraitMotion=portrait;portraitRest=portrait.anchoredPosition;
        portraitBaseAnchorMin=portrait.anchorMin;portraitBaseAnchorMax=portrait.anchorMax;
        portraitReveal=portrait.gameObject.AddComponent<CanvasGroup>();
        portraitReveal.blocksRaycasts=false;portraitReveal.interactable=false;
        pinoResultPortrait=portrait.gameObject.AddComponent<Image>();
        pinoResultPortrait.preserveAspect=true;pinoResultPortrait.raycastTarget=false;
        pinoResultPortrait.gameObject.SetActive(false);
        reactionStrip=ResultArt(visual,"ReactionStrip","04_Reaction",.018f,.006f,.966f,.133f,Color.white);
        reactionLabel=PrintText(visual,"PinoReaction","",.12f,.030f,.874f,.119f,30,ink,center);
        reactionLabel.enableWordWrapping=true;
        reactionLabel.fontSizeMin=23f;
        reactionLabel.lineSpacing=2f;
        reactionLabel.overflowMode=TextOverflowModes.Overflow;
        ApplyPinoRevealAlpha(0f);

        // The wide sloped cream sheet is a separate asset. All statistics
        // use one transparent group; their text and count-up remain live.
        var stats=RuruConsoleUI.Region(stage,"ResultStatisticsCard",.3385f,.19f,.968f,.865f);
        songLabel=PrintText(stats,"SongTitle","SONG RESULT",.135f,.89f,.595f,.985f,62,ink);
        var outcome=RuruConsoleUI.Region(stats,"Outcome",.63f,.89f,1,.985f);
        outcomeMotion=outcome;outcomeRest=outcome.anchoredPosition;
        outcomeReveal=outcome.gameObject.AddComponent<CanvasGroup>();
        outcomeReveal.blocksRaycasts=false;outcomeReveal.interactable=false;
        outcomeReveal.alpha=0f;
        outcomePlate=ResultArt(outcome,"OutcomePlate","07_Outcome",0,0,1,1,PrintedOutcomeColor("CLEAR"));
        outcomeAccent=RuruConsoleUI.Strip(outcome,"Accent",.12f,.04f,.88f,.075f,Color.clear);
        BuildBeatWave(outcome);
        resultLabel=PrintText(outcome,"Label","RESULT",.13f,.13f,.87f,.94f,49,paper,center,true);
        resultLabel.fontSizeMin=24;
        // Independent sibling, centered directly above the outcome banner.
        // Its top stays inside the cream information surface at 16:9.
        newRecordLabel=PrintText(stats,"NewRecord","",.63f,.997f,1,1.052f,29,RecordInk,center,true);
        newRecordLabel.fontSizeMin=22f;
        newRecordLabel.raycastTarget=false;
        newRecordLabel.color=WithAlpha(RecordInk,0f);
        RuruConsoleUI.Strip(stats,"HeaderRule",.12f,.853f,1,.857f,ResultRule);

        var score=RuruConsoleUI.Region(stats,"ScoreDisplay",.09f,.49f,1,.845f);
        var scoreCaption=PrintText(score,"ScoreCaption","SCORE",.035f,.79f,.32f,.99f,34,ink);
        scoreCaption.characterSpacing=1.4f;
        scoreLabel=PrintText(score,"ScoreValue","0",.035f,.19f,.70f,.79f,108,ink);
        scoreLabel.fontSizeMin=56;
        scoreLabel.characterSpacing=-1.5f;
        perfectScoreLayers=scoreLabel.gameObject.AddComponent<RuruPerfectScoreLayers>();
        perfectScoreLayers.Initialize(scoreLabel,ResultInk,PerfectLavender,PerfectMint);
        var rank=RuruConsoleUI.Region(score,"RankBadge",.73f,.17f,.99f,.99f);
        rankReveal=rank.gameObject.AddComponent<CanvasGroup>();
        rankReveal.alpha=0f;rankReveal.blocksRaycasts=false;rankReveal.interactable=false;
        var rankCaption=PrintText(rank,"RankCaption","RANK",.04f,.76f,.96f,.99f,34,ink,center);
        rankCaption.characterSpacing=1.4f;
        rankLabel=PrintText(rank,"RankValue","-",.02f,.025f,.98f,.76f,148,PrintedRankColor("A"),center,true);
        rankLabel.characterSpacing=-2f;
        rankLabel.fontSizeMin=64f;
        // The original PNGs have generous transparent top padding. Extend
        // only the new image's canvas, not the existing rank or score slots.
        rankHalo=RuruConsoleUI.Region(rank,"RankSilhouetteHalo",-.0376f,-.101f,1.0376f,1.131f).gameObject.AddComponent<Image>();
        rankHalo.preserveAspect=true;rankHalo.raycastTarget=false;rankHalo.enabled=false;
        rankArt=RuruConsoleUI.Region(rank,"RankOriginalSticker",.02f,-.035f,.98f,1.065f).gameObject.AddComponent<Image>();
        rankArt.preserveAspect=true;rankArt.raycastTarget=false;rankArt.enabled=false;
        var track=ResultArt(score,"ScoreTrack","09_ScoreTrack",0,.018f,.985f,.148f,Color.white);
        var fillArea=RuruConsoleUI.Region(track.transform,"FillArea",.006f,.18f,.994f,.82f);
        scoreFill=RuruConsoleUI.Strip(fillArea,"ScoreFill",0,0,0,1,PrintedScoreColor("A")).rectTransform;
        scoreSweep=RuruConsoleUI.Strip(fillArea,"ScoreSweep",0,0,0,1,Color.clear);

        // Transient failure heading occupies the gap above the song title.
        failedOverlay=PrintText(stage,"FailedHeading","FAILED",.43f,.875f,.66f,.925f,46,WithAlpha(PrintedRankColor("F"),0f),center,true);
        RuruConsoleUI.Strip(stats,"JudgmentRule",.048f,.467f,1,.471f,ResultRule);
        // Timing counts deserve the same typographic hierarchy as the five
        // judgement totals. Only redistribute the existing judgement band.
        string[] judgments={"PERFECT","GREAT","GOOD","MISS","HIT","FAST","LATE"};
        Color[] accents={new Color32(231,191,44,255),new Color32(57,194,149,255),
            new Color32(76,165,216,255),new Color32(238,92,148,255),new Color32(240,156,84,255),
            new Color32(65,137,195,255),new Color32(198,75,123,255)};
        judgmentValues=new TMP_Text[5];
        judgmentGroups=new CanvasGroup[judgments.Length];
        const float bandLeft=.047f,bandRight=1f,gap=.009f,pairGap=.018f;
        float width=(bandRight-bandLeft-5f*gap-pairGap)/judgments.Length;
        for(int i=0;i<judgments.Length;i++)
        {
            float left=bandLeft+i*(width+gap)+(i>=5?pairGap-gap:0f);
            var cell=RuruConsoleUI.Region(stats,"Judgment_"+judgments[i],left,.253f,left+width,.45f);
            judgmentGroups[i]=cell.gameObject.AddComponent<CanvasGroup>();
            judgmentGroups[i].alpha=0f;judgmentGroups[i].blocksRaycasts=false;judgmentGroups[i].interactable=false;
            Color textInk=i==5?new Color32(40,92,145,255):i==6?new Color32(164,49,80,255):ink;
            var caption=PrintText(cell,"Caption",judgments[i],.02f,.68f,.98f,.96f,31,textInk,center);
            caption.fontSizeMin=22f;
            ResultArt(cell,"JudgmentAccent","08_JudgmentAccent",.02f,.59f,.98f,.643f,accents[i]);
            var value=PrintText(cell,"Value","0",.02f,.03f,.98f,.56f,63,textInk,center);
            value.characterSpacing=-.5f;
            if(i<judgmentValues.Length)judgmentValues[i]=value;
            else if(i==5)fastLabel=value;
            else lateLabel=value;
        }
        ApplyTimingVisibility(SaveManager.FastLateDisplayEnabled);
        SetTimingSummary(0,0);
        string[] details={"MAX COMBO","정확도","최고 기록"};
        detailValues=new TMP_Text[details.Length];
        detailCaptions=new TMP_Text[details.Length];
        RuruConsoleUI.Strip(stats,"DetailRule",0,.228f,1,.232f,ResultRule);
        for(int i=0;i<details.Length;i++)
        {
            float left=.065f+i*.31f;
            detailCaptions[i]=PrintText(stats,"DetailCaption"+i,details[i],left,.129f,left+.285f,.206f,30,ink);
            detailValues[i]=PrintText(stats,"DetailValue"+i,"-",left,.018f,left+.285f,.127f,57,ink);
        }
        var retry=ResultAction(stage,"ResultRetry","다시 도전",.548f,.752f,true,ReloadSong);
        var songs=ResultAction(stage,"ResultSongSelect","곡 선택",.764f,.968f,false,ReturnToSongs);
        resultKeyboardButtons=new[]{retry,songs};
        SetResultActionsEnabled(false);
        resultPanel.SetActive(false);
    }

    private void ReloadSong()
    {
        if (!actionsReady || SceneLoadingTransition.IsLoading)
            return;
        if(SceneLoadingTransition.Load("Mouse"))
        {
            if(resultMusic!=null)resultMusic.StopMusic();
            if(resultKeyboardButtons!=null)RuruMenuMotion.Accept(resultKeyboardButtons[0]);
        }
    }

    private void ReturnToSongs()
    {
        if (!actionsReady || SceneLoadingTransition.IsLoading)
            return;
        bool loaded = clearedForStory
            ? StoryFlow.Load(StoryTrigger.AfterSongClear, "SongSelectScene", storyChart)
            : SceneLoadingTransition.Load("SongSelectScene");
        if (loaded)
        {
            if(resultMusic!=null)resultMusic.StopMusic();
            if(resultKeyboardButtons!=null)RuruMenuMotion.Accept(resultKeyboardButtons[1]);
            MouseModeSongSelection.Choose(null);
        }
    }
}
