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
    private TMP_Text resultLabel;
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
                CompleteReveal();
                return; // Never interpret the same input as a result action.
            }
            ApplyReveal(elapsed);
            if(elapsed>=ScoreDuration(finalScore)+RankRevealDuration(finalRank))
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
                (Mathf.Sin((elapsed-PortraitSlideSeconds)*2f*Mathf.PI/3f)*3f);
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
        return rank=="SS"||rank=="S"?.26f:rank=="F"?.22f:.20f;
    }

    public static float RankRevealScale(string rank,float progress)
    {
        float t=Mathf.Clamp01(progress);
        if(rank=="F")return Mathf.Lerp(.90f,1f,t);
        bool high=rank=="SS"||rank=="S";
        float from=high?.85f:.90f, peak=high?1.12f:1.04f;
        return t<.55f?Mathf.Lerp(from,peak,1f-Mathf.Pow(1f-t/.55f,2f)):
            Mathf.Lerp(peak,1f,(t-.55f)/.45f);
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
        float p=Mathf.Clamp01(rankTime/RankRevealDuration(finalRank));
        if(rankReveal!=null)
        {
            rankReveal.alpha=rankTime<0f?0f:Mathf.Clamp01(p*5f);
            rankReveal.transform.localScale=Vector3.one*RankRevealScale(finalRank,p);
        }
        if(failedOverlay!=null)
            failedOverlay.color=WithAlpha(failedOverlay.color,finalRank=="F"?p:0f);
        if(portraitMotion!=null)
        {
            float t=Mathf.Clamp01(elapsed/PortraitSlideSeconds);
            portraitMotion.anchoredPosition=portraitRest+Vector2.left*(110f*Mathf.Pow(1f-t,3f));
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
        ApplyReveal(ScoreDuration(finalScore)+RankRevealDuration(finalRank)+.001f);
        if(rankReveal!=null){rankReveal.alpha=1f;rankReveal.transform.localScale=Vector3.one;}
        if(portraitMotion!=null)portraitMotion.anchoredPosition=portraitRest;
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
            perfect,great,good,miss,chartPlayer.MaxCombo,chartPlayer.EmptyClickCount,chartPlayer.AccuracyPercent);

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
        int hitCount,int perfect,int great,int good,int miss,int maxCombo,int emptyClick,float accuracy)
    {
        if (songLabel != null)
            songLabel.text = selection != null
                ? MouseModeSongSelection.DisplayTitle(selection) : "SONG RESULT";
        if (resultLabel != null)
        {
            resultLabel.text = failed ? "FAILED" : newBest ? "NEW RECORD!" : "CLEAR";
            resultLabel.color = failed ? RankColor("F") : newBest ? RuruConsoleUI.Mint : RuruConsoleUI.Paper;
        }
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
            rankLabel.color=RankColor(finalRank);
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
    public void EditorQAPreview(string rank,bool newBest)
    {
        if(!RuruEditorQARunner.Active||chartPlayer==null||resultPanel==null)return;
        int score=rank=="SS"?1000000:rank=="S"?950000:rank=="A"?850000:
            rank=="B"?772927:rank=="C"?650000:420000;
        bool failed=rank=="F";
        finished=true;
        clearedForStory=false;
        storyChart=null;
        var selection=chartPlayer.ActiveChartAsset;
        int count=0;
        if(selection!=null&&selection.data!=null)
            foreach(var note in selection.data.notes)
                if(note!=null)count+=note.kind==MouseModeNoteKind.Wheel?2:1;
        count=Mathf.Max(1,count);
        int perfect=rank=="SS"?count:Mathf.RoundToInt(count*(failed?.35f:.65f));
        int great=rank=="SS"?0:Mathf.RoundToInt((count-perfect)*.50f);
        int good=rank=="SS"?0:Mathf.RoundToInt((count-perfect-great)*.60f);
        int miss=count-perfect-great-good;
        int hitCount=rank=="SS"?0:failed?5:1;
        float accuracy=(perfect+.8f*great+.5f*good)*100f/count;
        PresentResult(selection,score,failed,newBest&&!failed,newBest&&!failed?score:Mathf.Max(score,900000),
            hitCount,perfect,great,good,miss,rank=="SS"?count:Mathf.Max(1,perfect/2),rank=="SS"?0:7,accuracy);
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

        // Match the story dialogue surface, drawn in front of the portrait.
        // Its lower edge remains behind the translucent dialogue band.
        var visual=RuruConsoleUI.Region(stage,"PinoMonitor",.065f,.15f,.405f,.86f);
        var portrait=RuruConsoleUI.Region(visual,"PortraitWell",-.055f,.10f,1.055f,1.03f);
        portraitMotion=portrait;portraitRest=portrait.anchoredPosition;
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
        songLabel=RuruConsoleUI.Text(stats,"SongTitle","SONG RESULT",.045f,.885f,.62f,.972f,40,paper);
        songLabel.characterSpacing=.6f;
        resultLabel=RuruConsoleUI.Text(stats,"Outcome","RESULT",.65f,.885f,.955f,.972f,32,paper,TextAlignmentOptions.MidlineRight,true);
        resultLabel.fontStyle=FontStyles.Bold|FontStyles.Italic;
        resultLabel.characterSpacing=1.5f;
        resultLabel.fontSizeMin=22f;
        var score=RuruConsoleUI.Region(stats,"ScoreDisplay",.04f,.59f,.96f,.875f);
        var scoreCaption=RuruConsoleUI.Text(score,"ScoreCaption","SCORE",.035f,.76f,.68f,.97f,22,muted,display:true);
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
            if(i>0)RuruConsoleUI.Strip(cell,"JudgmentSeparator",0,.10f,.008f,.88f,new Color32(103,84,127,255));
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
        SceneLoadingTransition.Load("Mouse");
    }

    private void ReturnToSongs()
    {
        if (!actionsReady || SceneLoadingTransition.IsLoading)
            return;
        bool loaded = clearedForStory
            ? StoryFlow.Load(StoryTrigger.AfterSongClear, "SongSelectScene", storyChart)
            : SceneLoadingTransition.Load("SongSelectScene");
        if (loaded) MouseModeSongSelection.Choose(null);
    }
}
