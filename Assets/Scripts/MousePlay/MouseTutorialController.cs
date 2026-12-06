using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LuluInBeat.MouseMode.ChartSystem;

/// <summary>
/// Authored first-play tutorial: a short conversation, six playable chapters,
/// and a playable-world return to song select. Uses the actual Mouse rhythm,
/// Pino and bullet systems; never substitutes button simulations for them.
/// The separate Tutorial scene shares the game's existing art and layout.
/// </summary>
[DefaultExecutionOrder(-500)]
[DisallowMultipleComponent]
public sealed class MouseTutorialController : MonoBehaviour
{
    private const string TutorialScene = "Tutorial";
    private const string SongSelectScene = "SongSelectScene";

    // Lemon Soda: 100 BPM, first observed beat at 0.02 s.
    // The actual song completion, not a fixed cutoff, ends the final chapter.
    // Movement is completed before music. Chapter 1 begins at the song origin.
    private static readonly float[] ChapterBeats = { 0f, 0f, 36f, 60f, 84f, 108f };
    private const float DodgeResolvedBeat = 107f;
    private static readonly string[] ChapterNames =
    {
        "피노 움직이기", "왼쪽 클릭", "오른쪽 클릭",
        "마우스 휠", "탄막 피하기", "실전 연습"
    };
    // Short, action-first instructions. The current action always remains visible
    // beside the play field while the dialogue window is closed.
    private static readonly string[] ChapterGuides = { "마우스로 이동", "원이 겹치면\n왼쪽 클릭", "원이 겹치면\n오른쪽 클릭", "시작과 끝에서\n휠 한 번씩", "마우스로\n붉은 탄막 회피", "노트를 맞히며\n탄막을 피해 줘." };
    private static readonly string[] ChapterSuccess =
    {
        "피노가 움직였어! 이제 손에 익었지?",
        "좋아! 왼쪽 클릭 타이밍을 잡았어.",
        "맞았어! 오른쪽 클릭도 잘했어.",
        "휠 노트도 해냈어!",
        "무사히 피해냈어. 계속 가 보자!",
        "연주와 회피를 함께 해냈어!"
    };
    private static readonly string[] ChapterLead =
    {
        "마우스를 움직이면 피노가 따라와. 먼저 가볍게 움직여 보자.",
        "이번에는 L 노트야. 원이 겹치는 순간 왼쪽 클릭!",
        "R 노트는 오른쪽 클릭이야. 앞에서 배운 박자를 기억해.",
        "W 노트는 시작과 끝에서 휠을 한 번씩 돌려. 이동 중에는 돌릴 필요 없어.",
        "빨간 건 노트가 아니야. 피노를 움직여 탄막을 피해!",
        "마지막이야. 노트 판정과 탄막 회피를 함께 해 보자."
    };
    private static readonly string[] Speaker = { "루루", "루루", "루루", "루루", "피노", "피노", "피노", "피노", "피노", "피노", "피노", "피노", "루루", "루루", "루루", "루루", "루루", "피노", "피노", "피노", "피노", "피노", "피노", "루루", "루루", "루루", "피노", "피노", "피노", "루루", "루루", "루루", "루루", "피노", "피노", "피노", "루루" };
    private static readonly string[] Opening = { "오늘은 세 곡만 하고 자야지.", "어제도 그렇게 말했던 것 같은데…", "뭐, 오늘은 진짜니까.", "새로운 곡이 있으면 그건 별개고.", "좋아, 오늘도 점검 시작!", "음악 데이터 정상. 연결 상태도 정상.", "오늘은 별일 없겠는데?", "…응? 잠깐.", "여기 있어야 할 신호가 왜 두 개지?", "이상하다. 조금 전까지만 해도 멀쩡했는데.", "이건… 바이러스 반응?!", "큰일 나기 전에 처리해야겠어!", "어디 보자… 오늘은 뭘 해 볼까.", "어라. 화면이 조금 달라졌네.", "조작 방식도 바뀐 건가?", "이런 업데이트는 공지라도 좀 해 주지.", "뭐, 해 보면 알겠지.", "이상 신호가 계속 늘고 있어.", "하나씩 확인해 보자. 아직 손쓸 수 있을 거야.", "엇? 연결이 들어왔다!", "화면 밖에서 누군가 게임을 시작했구나.", "저 움직임… 입력 신호랑 내 움직임이 연결된 건가?", "잘됐어! 이 신호를 이용하면 이상 데이터를 처리할 수 있겠는데?", "마우스로 움직이는 방식인가 봐.", "키보드에 손 올려 놨는데.", "이것도 나름 재미있겠네.", "잠깐, 이렇게 빠르게 움직인다고?!", "아직 아무것도 준비 안 됐는데…", "으음, 침착하자. 입력에 맞춰 움직이면 돼.", "처음 보는 방식이니까 연습부터 해야겠다.", "처음부터 어려운 곡에 들어가는 건 좀 그렇고.", "…아니, 사실 조금 해 보고 싶긴 한데.", "일단 연습 모드부터.", "이상 신호가 있는 구역부터 살펴볼까.", "좋아! 움직임을 익히고, 박자에 맞춰 데이터를 처리하자.", "이번에는 내가 먼저 지켜내 보겠어!", "그럼 시작해 볼까." };
    private static readonly string[] Closing = { "…이제 조작법은 알겠어.", "이 구역의 이상 반응이 잠잠해졌어!" };

    private TutorialStoryData storyData;
    private StoryLine[] openingLines, closingLines;

    private static StoryLine[] DefaultLines(string[] speakers, string[] lines, int[] expressions = null)
    {
        var result = new StoryLine[lines.Length];
        for (int i = 0; i < lines.Length; i++)
            result[i] = new StoryLine { speaker = speakers[i], text = lines[i],
                expression = expressions != null ? expressions[i] : -1, hideLeft=speakers[i]=="피노", hideRight=speakers[i]=="루루" };
        return result;
    }

    private static StoryLine[] ValidLines(StoryLine[] source, StoryLine[] fallback)
    {
        if (source == null) return fallback;
        return Array.FindAll(source, line => line != null);
    }

    private static string ChapterText(string[] edited, string[] defaults, int index)
    {
        return edited != null && index < edited.Length && edited[index] != null
            ? edited[index] : defaults[index];
    }

    private void LoadStoryData()
    {
        storyData = Resources.Load<TutorialStoryData>("TutorialStory");
        openingLines = ValidLines(storyData != null ? storyData.opening : null,
            DefaultLines(Speaker, Opening, OpeningPortraits));
        closingLines = ValidLines(storyData != null ? storyData.closing : null,
            DefaultLines(new[] { "루루", "피노" }, Closing));
        string[] moved =
        {
            "엇? 연결이 들어왔다!", "화면 밖에서 누군가 게임을 시작했구나.",
            "저 움직임… 입력 신호랑 내 움직임이 연결된 건가?",
            "잘됐어! 이 신호를 이용하면 이상 데이터를 처리할 수 있겠는데?",
            "잠깐, 이렇게 빠르게 움직인다고?!", "아직 아무것도 준비 안 됐는데…",
            "으음, 침착하자. 입력에 맞춰 움직이면 돼."
        };
        var remaining = new List<StoryLine>();
        foreach (var line in openingLines)
        {
            if (line.speaker == "피노" && Array.IndexOf(moved, line.text) >= 0) movementDialogue.Add(line);
            else remaining.Add(line);
        }
        openingLines = remaining.ToArray();
    }

    private readonly List<StoryLine> movementDialogue = new List<StoryLine>();
    private bool movementPreludeActive, movementPreludeDone;
    private RectTransform profileWindow;
    private Image profilePortrait;
    private TMP_Text profileText, profileHint;
    private Sprite profileDisc;
    private Texture2D profileDiscTexture;
    public bool IsLeavingPractice => changingScene;

    public static bool MovementPreludeCanStartSong(float distance, bool dialogueDone, bool neutral, bool focused)
        => distance >= 110f && dialogueDone && neutral && focused;

    private MouseBootSequenceUI boot;
    private MouseModeChartPlayer chartPlayer;
    private MouseModeBulletDirector bullets;
    private PinoMouseCursorUI pinoController;
    private RectTransform pinoRect;
    private Canvas gameplayCanvas;
    private TMP_FontAsset gameFont;

    private GameObject dialogueOverlay;
    private GameObject guideRoot;
    private int presentedGuideChapter=-1;
    private bool presentedGuideSuccess;
    private CanvasGroup guideOcclusionGroup, profileOcclusionGroup;
    private readonly Vector3[] pinoWorldCorners = new Vector3[4];
    private TextMeshProUGUI speakerText;
    private string activeSpeaker = "";
    private void SetSpeaker(string raw)
    {
        activeSpeaker=raw??"";
        if(speakerText==null)return;
        string display=RuruLocale.Speaker(activeSpeaker);
        RuruLocale.PrepareFont(speakerText.font,display);
        speakerText.text=display;
    }
    private TextMeshProUGUI dialogueText;
    private RuruDialogueTools dialogueTools;
    private static bool retryPracticeOnly;
    private static bool requestedStoryFreeReplay;
    private bool storyFreeReplay;
    public static void RequestStoryFreeReplay(bool enabled=true){requestedStoryFreeReplay=enabled;}
    public static bool ConsumeStoryFreeReplay(){bool requested=requestedStoryFreeReplay;requestedStoryFreeReplay=false;return requested;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetReplayRequest(){requestedStoryFreeReplay=false;retryPracticeOnly=false;}
    public static void RequestPracticeRetry(bool enabled=true){retryPracticeOnly=enabled;}
    private bool allStepsPassed;
    private bool enteringPractice;
    private GameObject practiceSkipConfirm;
    private bool guideWasVisibleBeforeSkip;
    private Button[] practiceSkipButtons;
    private int practiceSkipIndex=1, skipInputFrame=-1;
    private readonly RuruMenuInputGate practiceSkipGate = new RuruMenuInputGate();
    public bool BlocksPauseInput => (practiceSkipConfirm!=null&&practiceSkipConfirm.activeSelf)||skipInputFrame==Time.frameCount||practiceSkipGate.Locked;
    public bool IsMenuClickSurface => !changingScene && ((dialogueOverlay!=null&&dialogueOverlay.activeInHierarchy)||(practiceSkipConfirm!=null&&practiceSkipConfirm.activeInHierarchy));
    private bool CanExitPractice => allStepsPassed || (SaveManager.Instance!=null && SaveManager.Instance.Data!=null && (SaveManager.Instance.Data.tutorialCompleted||SaveManager.Instance.Data.tutorialSkipped));
    private TextMeshProUGUI dialogueButtonLabel;
    private Image luluPortrait, pinoPortrait;
    private Image openingBackdrop;
    private int luluExpression = 1, pinoExpression = 1;
    private RuruOriginalUITheme conversationTheme;
    // Indices refer to the authored expression sprites in the shared theme.
    // Lulu: thinking, neutral, dissatisfied, encouraging.
    // Pino: worried, neutral, confident, introducing, questioning.
    private static readonly int[] OpeningPortraits = { 1, 0, 1, 1, 1, 2, 1, 4, 0, 4, 0, 2, 1, 0, 0, 1, 1, 0, 2, 4, 1, 4, 2, 0, 1, 1, 4, 0, 2, 1, 0, 1, 1, 0, 2, 1, 1 };
    private TextMeshProUGUI guideTitle;
    private TextMeshProUGUI guideBody;
    private Image guideIcon;
    private Coroutine dialogueRevealRoutine;
    private int guideIconChapter = -1;
    private float nextGuideRefresh;
    private float feedbackExpires;
    private string feedbackMessage;
    private Button nextButton;
    private Button replayButton;
    private Button songSelectButton;

    private readonly bool[] passed = new bool[6];
    private readonly int[] noteSuccesses = new int[6];
    private readonly HashSet<int> startedWheels = new HashSet<int>();
    private int mixedInputMask;
    private readonly float[] distanceMoved = new float[6];
    private Vector2 previousPinoPosition;
    private bool hasPreviousPosition;
    private int currentChapter = -1;
    private int introIndex;
    private int outroIndex;
    private int hitsAtDodgeStart;
    private bool playStarted;
    private bool completed;
    private bool changingScene;
    private bool checkpointOpen;
    private bool resumingCheckpoint;
    private float storedTimeScale = 1f;
    private bool storedAudioPause;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterBootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapWhenOpenedDirectly()
    {
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.IsValid() || scene.name != TutorialScene)
            return;

        foreach (Canvas canvas in FindObjectsOfType<Canvas>(true))
        {
            if (canvas.gameObject.scene != scene ||
                canvas.name != "GameplayCanvas")
                continue;

            if (canvas.GetComponent<MouseTutorialController>() == null)
                canvas.gameObject.AddComponent<MouseTutorialController>();
            return;
        }
        Debug.LogError("[Tutorial] GameplayCanvas is missing.");
    }

    private void Awake()
    {
        gameplayCanvas = GetComponent<Canvas>();
        boot = FindObjectOfType<MouseBootSequenceUI>();
        chartPlayer = FindObjectOfType<MouseModeChartPlayer>();
        bullets = FindObjectOfType<MouseModeBulletDirector>();
        pinoController = FindObjectOfType<PinoMouseCursorUI>();
        pinoRect = pinoController != null
            ? pinoController.transform as RectTransform : null;

        if (gameplayCanvas == null || boot == null ||
            chartPlayer == null || pinoController == null ||
            chartPlayer.ActiveChartAsset == null ||
            chartPlayer.ActiveChartAsset.data == null)
        {
            Debug.LogError("[Tutorial] The tutorial scene is missing game systems.");
            enabled = false;
            return;
        }

        // sceneLoaded is after every scene Awake, but before Start.
        // Let MouseBootSequenceUI run its genuine power-on/READY/GO only
        // after the conversation finishes.
        boot.enabled = false;
        if (bullets != null)
        {
            bullets.SetTutorialSafety(true);
            bullets.PinoHit += OnPinoHit;
        }
        chartPlayer.NotePhaseJudged += OnNoteJudged;
        chartPlayer.SongCompleted += OnSongFinished;

        gameFont = LocateGameFont();
        LoadStoryData();
        BuildDialogue();
        BuildGuide();
        storyFreeReplay=ConsumeStoryFreeReplay();
        bool practiceRetry=retryPracticeOnly;
        retryPracticeOnly=false;
        if(storyFreeReplay)BeginPractice();
        else if(practiceRetry){ShowOpening();SkipOpening();}
        else ShowOpening();
    }

    private void OnDestroy()
    {
        RuruSfx.StopErrorLine(this);
        if (checkpointOpen)
            RestoreGameplayClock();
        if (profileDisc != null) Destroy(profileDisc);
        if (profileDiscTexture != null) Destroy(profileDiscTexture);
        if (bullets != null)
            bullets.PinoHit -= OnPinoHit;
        if (chartPlayer != null)
        {
            chartPlayer.NotePhaseJudged -= OnNoteJudged;
            chartPlayer.SongCompleted -= OnSongFinished;
        }
    }

    private static TMP_FontAsset LocateGameFont()
    {
        return RuruConsoleUI.Font();
    }

    // Compare the actual rendered Pino bounds in each panel's local space,
    // rather than the OS cursor (which is locked during play).
    public static float PracticePanelTargetAlpha(Rect panel, Rect pino)
    {
        float gapX = Mathf.Max(0f, Mathf.Max(panel.xMin-pino.xMax,pino.xMin-panel.xMax));
        float gapY = Mathf.Max(0f, Mathf.Max(panel.yMin-pino.yMax,pino.yMin-panel.yMax));
        float gap = Mathf.Sqrt(gapX*gapX+gapY*gapY);
        return Mathf.Lerp(.18f,1f,Mathf.SmoothStep(0f,1f,Mathf.Clamp01(gap/64f)));
    }

    private void LateUpdate()
    {
        bool playing = !changingScene && !completed && !SceneLoadingTransition.IsLoading &&
            Application.isFocused && pinoController!=null && !pinoController.IsPaused &&
            pinoRect!=null && pinoRect.gameObject.activeInHierarchy &&
            (movementPreludeActive || (playStarted && boot!=null && boot.IsGameplayStarted));
        if(playing) pinoRect.GetWorldCorners(pinoWorldCorners);
        UpdatePracticePanelAlpha(guideOcclusionGroup,playing);
        UpdatePracticePanelAlpha(profileOcclusionGroup,playing);
    }

    private void UpdatePracticePanelAlpha(CanvasGroup group,bool playing)
    {
        if(group==null)return;
        if(!group.gameObject.activeInHierarchy){group.alpha=1f;return;}
        float target=1f;
        var panel=group.transform as RectTransform;
        if(playing && panel!=null)
        {
            Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            Vector2 max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            for(int i=0;i<4;i++)
            {
                Vector2 local=panel.InverseTransformPoint(pinoWorldCorners[i]);
                min=Vector2.Min(min,local);
                max=Vector2.Max(max,local);
            }
            target=PracticePanelTargetAlpha(panel.rect,Rect.MinMaxRect(min.x,min.y,max.x,max.y));
        }
        // Fast fade when entering; gentle recovery when moving away.
        // Alpha is visual only: existing skip button input remains unchanged.
        float seconds=target<group.alpha?.075f:.18f;
        group.alpha=Mathf.MoveTowards(group.alpha,target,.82f*Time.unscaledDeltaTime/seconds);
    }

    private void Update()
    {
        if(changingScene)return;
        if(practiceSkipConfirm!=null&&practiceSkipConfirm.activeSelf)
        {
            if(!Application.isFocused||practiceSkipGate.Locked)return;
            if(Input.GetKeyDown(KeyCode.Escape))ClosePracticeSkip();
            else RuruDialogueTools.NavigateButtons(practiceSkipButtons,ref practiceSkipIndex);
            return;
        }
        if(playStarted&&!completed&&Application.isFocused&&Input.GetKeyDown(KeyCode.Tab)){RequestPracticeSkip();return;}
        if (movementPreludeActive) return;
        if(dialogueOverlay!=null&&dialogueOverlay.activeInHierarchy&&completed&&nextButton!=null&&!nextButton.gameObject.activeSelf)
        {
            if(!dialogueTools.Busy&&RuruDialogueTools.SubmitPressed()){if(dialogueTools.TryAcceptAction(.25f)){if(CanExitPractice)GoToSongSelect();else RepeatTutorial();}return;}
            if(!dialogueTools.Busy&&Input.GetKeyDown(KeyCode.R)){if(dialogueTools.TryAcceptAction(.25f))RepeatTutorial();return;}
            if(dialogueTools.Busy||Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.H)||Input.GetKeyDown(KeyCode.A)) { dialogueTools.HandleEscape(true); return; }
        }
        if(dialogueTools!=null)
        {
            dialogueTools.HandleEscape(dialogueOverlay.activeInHierarchy&&!enteringPractice&&!changingScene&&nextButton.gameObject.activeSelf);
            dialogueTools.Tick(dialogueOverlay.activeSelf,dialogueRevealRoutine==null,nextButton.gameObject.activeSelf&&!enteringPractice&&!changingScene);
        }
        if (!playStarted || completed || changingScene || checkpointOpen ||
            chartPlayer == null || !chartPlayer.IsChartPlaying ||
            boot == null || !boot.IsGameplayStarted ||
            pinoController == null || pinoController.IsPaused)
            return;

        float songTime = chartPlayer.SongElapsedSeconds;
        MouseModeChartData chart = chartPlayer.ActiveChartAsset.data;
        int chapter = movementPreludeDone ? 1 : 0;
        while (chapter < 5 &&
            songTime >= MouseModeChartTiming.BeatToSeconds(chart,
                ChapterBeats[chapter + 1]))
            chapter++;

        if (chapter != currentChapter)
        {
            if (currentChapter >= 0)
                FinalizeChapter(currentChapter);

            currentChapter = chapter;
            previousPinoPosition = pinoRect != null
                ? pinoRect.anchoredPosition : Vector2.zero;
            hasPreviousPosition = true;
            guideIconChapter = -1;
            feedbackMessage = null;
            if (currentChapter == 4)
                hitsAtDodgeStart = bullets != null ? bullets.HitCount : 0;
            UpdateGuide();
            // Teaching instructions stay on the non-blocking guide. No story or
            // portrait overlay interrupts the music during practice.
        }

        if (hasPreviousPosition && pinoRect != null)
        {
            Vector2 now = pinoRect.anchoredPosition;
            distanceMoved[currentChapter] += Vector2.Distance(now, previousPinoPosition);
            previousPinoPosition = now;
        }

        if (IsSuccessful(currentChapter) && !passed[currentChapter])
        {
            passed[currentChapter] = true;
            feedbackMessage = null;
            UpdateGuide();
        }
        else if (Time.unscaledTime >= nextGuideRefresh)
        {
            nextGuideRefresh = Time.unscaledTime + 0.15f;
            UpdateGuide();
        }
    }

    private void OnNoteJudged(MouseModeNoteKind kind, int id, bool isWheelEnd, string judgement)
    {
        if (!playStarted || completed || currentChapter < 0)
            return;
        if (kind == MouseModeNoteKind.Wheel && !isWheelEnd)
        {
            if (judgement != "MISS") startedWheels.Add(id);
            ShowLiveFeedback(judgement == "MISS" ? "괜찮아. 다음 W 노트의 시작을 맞춰 보자." :
                "좋아! 끝점에 도착하면 휠을 한 번 더 돌려 줘.", 1.4f);
            return;
        }

        bool completeWheel = kind != MouseModeNoteKind.Wheel ||
            startedWheels.Remove(id);
        if (judgement == "MISS" || !completeWheel)
        {
            ShowLiveFeedback("괜찮아. 원이 만나는 순간에 맞춰 봐.", 1.7f);
            return;
        }

        if (currentChapter == 5)
            mixedInputMask |= 1 << (int)kind;

        // Both wheel endpoints must be judged; intermediate scrolls are optional.
        // The last chapter needs all three input families.
        if (currentChapter == 1 || currentChapter == 2 ||
            currentChapter == 3 || currentChapter == 5)
        {
            noteSuccesses[currentChapter]++;
            ShowLiveFeedback(judgement == "PERFECT" ?
                "딱 맞았어! 좋은 타이밍이야." :
                "좋아, 타이밍을 잡았어!", 1.0f);
            if (IsSuccessful(currentChapter))
            {
                passed[currentChapter] = true;
                UpdateGuide();
            }
        }
    }

    private void OnPinoHit(int stability)
    {
        // Preserve the gameplay damage feedback; the extra guide tells the
        // player what to do instead of repeating a failure message.
        if (currentChapter >= 4)
            ShowLiveFeedback("앗, 탄막이야! 빨간 공격에서 멀어져 봐.", 2.0f);
    }

    private bool IsSuccessful(int chapter)
    {
        switch (chapter)
        {
            case 0: return distanceMoved[0] >= 110f;
            case 1:
            case 2:
            case 3: return noteSuccesses[chapter] >= 1;
            case 4:
                // Only award dodge completion after both guided attacks
                // have passed, not before the first projectile appears.
                return chartPlayer != null &&
                    chartPlayer.SongElapsedSeconds >=
                        MouseModeChartTiming.BeatToSeconds(
                            chartPlayer.ActiveChartAsset.data, DodgeResolvedBeat) &&
                    distanceMoved[4] >= 100f &&
                    (bullets == null || bullets.HitCount - hitsAtDodgeStart <= 1);
            case 5:
                return mixedInputMask == 7 && distanceMoved[5] >= 60f;
            default: return false;
        }
    }

    private void FinalizeChapter(int chapter)
    {
        if (chapter < 0 || chapter >= passed.Length)
            return;
        passed[chapter] = passed[chapter] || IsSuccessful(chapter);
    }

    private void OnSongFinished()
    {
        if (!completed && playStarted)
            FinishTutorial();
    }

    private void ShowOpening()
    {
        completed = false;
        playStarted = false;
        introIndex = 0;
        dialogueOverlay.SetActive(true);
        guideRoot.SetActive(false);
        if(openingBackdrop!=null) openingBackdrop.enabled=true;
        replayButton.gameObject.SetActive(false);
        songSelectButton.gameObject.SetActive(false);
        nextButton.gameObject.SetActive(true);
        if (openingLines.Length == 0) { BeginPractice(); return; }
        ShowOpeningLine();
    }

    private void ShowOpeningLine()
    {
        StoryLine line = openingLines[introIndex];
        SetSpeaker(line.speaker);
        RuruLocale.Render(dialogueText,line.text ?? "");
        dialogueTools.Record(speakerText.text,dialogueText.text);
        RuruLocale.Bind(dialogueButtonLabel,introIndex == openingLines.Length - 1 ? "연습 시작" : "다음");
        ApplyStoryBackground(line, true);
        UpdatePortrait(line);
        RuruSfx.ErrorLine(line,this);
        StartDialogueReveal();
    }

    private void NextDialogue()
    {
        if (changingScene || enteringPractice || (dialogueTools!=null&&dialogueTools.Busy))
            return;
        if (dialogueTools != null && !dialogueTools.TryAcceptAction()) return;
        if (FinishCurrentDialogueReveal())
            return;
        RuruSfx.Play(RuruSfx.Cue.DialogueNext);
        if (completed)
        {
            AdvanceClosing();
            return;
        }
        if (checkpointOpen)
        {
            ContinueAfterCheckpoint();
            return;
        }

        if (introIndex + 1 < openingLines.Length)
        {
            string previous=openingLines[introIndex].speaker;
            introIndex++;
            if(previous!=openingLines[introIndex].speaker||NeedsStoryCut(openingLines[introIndex-1],openingLines[introIndex]))StartCoroutine(dialogueTools.Cut(ShowOpeningLine));
            else ShowOpeningLine();
            return;
        }

        StartCoroutine(EnterPractice());
    }

    private void SkipDialogue()
    {
        if(changingScene||enteringPractice||dialogueTools.Busy)return;
        if(completed)
        {
            FinishCurrentDialogueReveal();
            if(CanExitPractice){GoToSongSelect();if(changingScene)return;}
            ShowClosingActions();
            return;
        }
        SkipOpening();
    }

    private void SkipOpening()
    {
        if(playStarted||completed||changingScene||enteringPractice||dialogueTools.Busy)return;
        FinishCurrentDialogueReveal();
        StartCoroutine(EnterPractice());
    }

    private IEnumerator EnterPractice()
    {
        if(enteringPractice)yield break;
        enteringPractice=true;
        RuruSfx.StopErrorLine(this);
        dialogueTools.StopAuto();
        dialogueTools.SetSkipAllowed(false);
        nextButton.interactable=false;
        do {yield return null;} while(!Application.isFocused||Input.GetMouseButton(0)||Input.GetMouseButton(1)||Mathf.Abs(Input.mouseScrollDelta.y)>.01f);
        // Switch under the opaque mask, then let the existing boot effect reveal gameplay.
        yield return StartCoroutine(dialogueTools.Cut(BeginPractice,false));
        enteringPractice=false;
    }

#if UNITY_EDITOR
    public float EditorQAChapterSeconds(int chapter)
    {
        return (float)MouseModeChartTiming.BeatToSeconds(chartPlayer.ActiveChartAsset.data,
            ChapterBeats[Mathf.Clamp(chapter,0,5)]);
    }

    public void EditorQAEnterPractice()
    {
        if(!RuruEditorQARunner.Active)return;
        StopAllCoroutines();
        dialogueRevealRoutine=null;
        dialogueTools.StopAuto();
        BeginPractice();
    }

    public void EditorQAClosing(bool success)
    {
        if(!RuruEditorQARunner.Active)return;
        StopAllCoroutines();
        dialogueRevealRoutine=null;
        dialogueTools.StopAuto();
        for(int i=0;i<passed.Length;i++)passed[i]=success;
        currentChapter=-1;
        FinishTutorial(true);
    }
#endif

    private void BeginPractice()
    {
        RuruSfx.StopErrorLine(this);
        dialogueOverlay.SetActive(false);
        guideRoot.SetActive(true);
        playStarted = true;
        if(openingBackdrop!=null) openingBackdrop.enabled=false;
        boot.enabled = true;
        UpdateGuide();
    }

    // Silent prelude: only real Pino movement and dialogue are enabled.
    public IEnumerator RunMovementPrelude()
    {
        while (enteringPractice || SceneLoadingTransition.IsLoading) yield return null;
        if (changingScene || completed || movementPreludeDone) yield break;
        movementPreludeActive = true;
        currentChapter = 0;
        distanceMoved[0] = 0f;
        hasPreviousPosition = false;
        guideRoot.SetActive(true);
        UpdateGuide();
        if(!storyFreeReplay)
        {
            BuildMovementProfile();
            profileWindow.gameObject.SetActive(true);
        }
        pinoController.SetTutorialFreeMovement(true);

        var lines = new List<StoryLine>();
        lines.Add(new StoryLine { speaker = "피노", expression = 3, text = "저기, 화면 밖에 있는 사람! 마우스를 움직여 줄래?" });
        lines.AddRange(movementDialogue);
        lines.Add(new StoryLine { speaker = "피노", expression = 4, text = "어라… 내 말은 안 들리는 건가?" });
        lines.Add(new StoryLine { speaker = "피노", expression = 0, text = "움직임은 연결되어 있는데, 목소리는 닿지 않네." });
        lines.Add(new StoryLine { speaker = "피노", expression = 2, text = "좋아! 이 신호만으로도 어떻게든 해 보자!" });
        int lineIndex = 0;
        float visible = 0f, autoWait = 0f;
        bool auto = false, lineFinished = false, dialogueDone = storyFreeReplay;
        if(!dialogueDone)ShowProfileLine(lines[0]);
        bool previousFrameValid = false;
        while (!changingScene && !completed)
        {
            bool allowed = Application.isFocused && !SceneLoadingTransition.IsLoading &&
                (practiceSkipConfirm == null || !practiceSkipConfirm.activeSelf) &&
                !practiceSkipGate.Locked && skipInputFrame != Time.frameCount;
            if (!allowed)
            {
                previousFrameValid = false;
                yield return null;
                continue;
            }
            if (pinoRect != null)
            {
                Vector2 now = pinoRect.anchoredPosition;
                if (previousFrameValid) distanceMoved[0] += Vector2.Distance(now, previousPinoPosition);
                previousPinoPosition = now;
                previousFrameValid = true;
            }
            if (!passed[0] && distanceMoved[0] >= 110f) { passed[0] = true; UpdateGuide(); }
            if (!dialogueDone)
            {
                if (Input.GetKeyDown(KeyCode.A)) auto = !auto;
                bool advance = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
                    Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                int count = profileText.textInfo.characterCount;
                if (!lineFinished)
                {
                    visible += Time.unscaledDeltaTime * 20f;
                    if (advance) visible = count;
                    int shown=Mathf.Min(count,Mathf.FloorToInt(visible));
                    if(!advance)RuruSfx.TypeCharacters(profileText,profileText.maxVisibleCharacters,shown);
                    profileText.maxVisibleCharacters = shown;
                    lineFinished = visible >= count;
                    autoWait = 0f;
                }
                else
                {
                    autoWait += Time.unscaledDeltaTime;
                    bool canAdvance = lineIndex != 0 || distanceMoved[0] >= 8f;
                    if (canAdvance && (advance || (auto && autoWait >= 1.8f)))
                    {
                        RuruSfx.Play(RuruSfx.Cue.DialogueNext);
                        lineIndex++;
                        if (lineIndex >= lines.Count)
                        {
                            dialogueDone = true;
                            profileWindow.gameObject.SetActive(false);
                        }
                        else
                        {
                            ShowProfileLine(lines[lineIndex]);
                            visible = autoWait = 0f;
                            lineFinished = false;
                        }
                    }
                }
                string hint = RuruLocale.Translate(MovementProfileHint(lineIndex, lineFinished, auto, distanceMoved[0]));
                if (profileHint.text != hint) { RuruLocale.PrepareFont(profileHint.font,hint); profileHint.text = hint; }
            }
            bool neutral = !Input.GetMouseButton(0) && !Input.GetMouseButton(1) &&
                Mathf.Abs(Input.mouseScrollDelta.y) <= .01f;
            if (MovementPreludeCanStartSong(distanceMoved[0], dialogueDone, neutral, Application.isFocused)) break;
            yield return null;
        }
        pinoController.SetTutorialFreeMovement(false);
        if(profileWindow!=null)profileWindow.gameObject.SetActive(false);
        movementPreludeActive = false;
        if (changingScene || completed) yield break;
        movementPreludeDone = true;
        passed[0] = true;
        currentChapter = 1;
        hasPreviousPosition = false;
        guideIconChapter = -1;
        UpdateGuide();
        yield return null;
    }

    public const float MovementProfileWidth = 736f;
    public const float MovementProfileHeight = 180f;
    public const float MovementProfileDiameter = 129f;
    public const float MovementProfileBodySize = 32f;

    private void BuildMovementProfile()
    {
        if (profileWindow != null) return;
        var stage = RuruConsoleUI.Stage(transform, "MovementProfileStage");
        profileWindow = RuruConsoleUI.Region(stage, "PinoMovementProfile",
            64f/1920f, 64f/1080f, (64f+MovementProfileWidth)/1920f,
            (64f+MovementProfileHeight)/1080f);
        profileOcclusionGroup=profileWindow.gameObject.AddComponent<CanvasGroup>();
        var shade=RuruConsoleUI.Region(profileWindow,"ProfileShade",0,0,1,1);
        var backing=AddImage(shade,Color.white,false);
        backing.sprite=Resources.Load<Sprite>("RuruArt/UI/Tutorial/T01_ReactionPanel");
        backing.type=Image.Type.Simple;
        if(backing.sprite==null)backing.color=new Color(1f,.96f,.96f,1f);
        const int size = 256;
        profileDiscTexture = new Texture2D(size,size,TextureFormat.RGBA32,false);
        profileDiscTexture.name = "PinoProfileCircle_Runtime";
        var pixels = new Color32[size*size];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            float radius=size*.5f;
            float d = Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(radius,radius));
            pixels[y*size+x] = new Color32(255,255,255,(byte)Mathf.RoundToInt(255f*Mathf.Clamp01(radius-d)));
        }
        profileDiscTexture.SetPixels32(pixels);
        profileDiscTexture.Apply(false,true);
        profileDisc = Sprite.Create(profileDiscTexture,new Rect(0,0,size,size),new Vector2(.5f,.5f));
        const float w = MovementProfileWidth, h = MovementProfileHeight, diameter = MovementProfileDiameter;
        float bottom=(h-diameter)*.5f;
        var rim = RuruConsoleUI.Region(profileWindow,"ProfileRim",11.5f/w,(bottom-9f)/h,163.5f/w,(bottom+diameter+14f)/h);
        var rimImage = AddImage(rim,Color.white,false);
        rimImage.sprite=Resources.Load<Sprite>("RuruArt/UI/Tutorial/T03_ProfileRing");
        rimImage.preserveAspect=true;
        var crop = RuruConsoleUI.Region(profileWindow,"CircularMask",20.7f/w,bottom/h,(20.7f+diameter)/w,(bottom+diameter)/h);
        var disc = AddImage(crop,RuruDialogueLayout.Cream,false); disc.sprite=profileDisc;
        crop.gameObject.AddComponent<Mask>().showMaskGraphic=true;
        var portrait = AddRect("OriginalPinoExpression",crop,new Vector2(.5f,.5f),new Vector2(.5f,.5f));
        profilePortrait = AddImage(portrait,Color.white,false);
        profilePortrait.preserveAspect = true;
        rim.SetAsLastSibling();
        var nameplate=RuruConsoleUI.Strip(profileWindow,"ProfileNameplate",.23f,.79f,.42f,1.03f,Color.white);
        nameplate.sprite=Resources.Load<Sprite>("RuruArt/UI/Tutorial/T05_Nameplate");
        var speaker=RuruConsoleUI.Text(profileWindow,"Speaker",RuruLocale.Speaker("피노"),.26f,.81f,.38f,1.01f,24f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
        StyleTutorialText(speaker,26f,22f);
        profileText=RuruConsoleUI.Text(profileWindow,"Speech","",180f/w,23f/h,700f/w,122f/h,MovementProfileBodySize,RuruConsoleUI.Ink,TextAlignmentOptions.TopLeft);
        StyleTutorialText(profileText,MovementProfileBodySize,22f);
        profileText.enableAutoSizing=false;
        profileText.enableWordWrapping=false;
        profileText.richText=false;
        profileText.overflowMode=TextOverflowModes.Overflow;
        profileHint=RuruConsoleUI.Text(profileWindow,"ContinueHint","",310f/w,126f/h,700f/w,148f/h,22f,RuruConsoleUI.Ink,TextAlignmentOptions.MidlineRight);
        StyleTutorialText(profileHint,22f,18f);
        profileHint.enableAutoSizing=true;
        profileHint.richText=false;
        profileWindow.gameObject.SetActive(false);
    }

    private void ShowProfileLine(StoryLine line)
    {
        var sprites = conversationTheme != null ? conversationTheme.pinoDialoguePortraits : null;
        int expression = Mathf.Clamp(line.expression,0,4);
        var sprite = StorySceneController.Portrait(line.rightPortrait,sprites,expression);
        profilePortrait.sprite=sprite;
        profilePortrait.enabled=sprite!=null;
        if(sprite!=null)
        {
            Vector4 placement=RuruDialogueLayout.PinoProfilePlacement(expression,sprite.rect.size);
            float scale=MovementProfileDiameter/112f;
            profilePortrait.rectTransform.sizeDelta=new Vector2(placement.x,placement.y)*scale;
            profilePortrait.rectTransform.anchoredPosition=new Vector2(placement.z,placement.w)*scale;
        }
        SetMovementProfileSpeech(RuruLocale.Translate(line.text??""));
    }

    // Korean syllables may wrap individually in TMP. Lay out whole authored
    // words using the current font's actual preferred widths, then disable
    // TMP's automatic wrapping so a word can never split mid-syllable.
    public static string WrapMovementProfileWords(string source,float width,Func<string,float> measure)
    {
        if(string.IsNullOrEmpty(source)||measure==null)return source??"";
        var result=new System.Text.StringBuilder();
        string[] paragraphs=source.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
        for(int p=0;p<paragraphs.Length;p++)
        {
            if(p>0)result.Append('\n');
            string current="";
            foreach(string word in paragraphs[p].Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate=current.Length==0?word:current+" "+word;
                if(current.Length>0&&measure(candidate)>width)
                {
                    result.Append(current).Append('\n');
                    current=word;
                }
                else current=candidate;
            }
            result.Append(current);
        }
        return result.ToString();
    }

    private void SetMovementProfileSpeech(string speech)
    {
        RuruConsoleUI.EnsureGlyphs(profileText.font,speech);
        Canvas.ForceUpdateCanvases();
        var rect=profileText.rectTransform.rect;
        float width=rect.width>30f?rect.width-2f:518f;
        float height=rect.height>30f?rect.height-2f:97f;
        string wrapped=speech;
        // Japanese uses TMP line-breaking rules rather than the Korean
        // word-based wrapper. Size is still measured against the same region.
        if(RuruLocale.Current==SongSelectLanguage.Japanese)
        {
            profileText.enableWordWrapping=true;
            for(float size=MovementProfileBodySize;size>=22f;size-=1f)
            {
                profileText.fontSize=size;
                if(profileText.GetPreferredValues(speech,width,32767f).y<=height)break;
            }
            profileText.text=speech;
            profileText.maxVisibleCharacters=0;
            profileText.ForceMeshUpdate();
            return;
        }
        profileText.enableWordWrapping=false;
        // Prefer the existing 30pt body. Reduce only when actual measured
        // line count/height requires it, never truncate a story line.
        for(float size=MovementProfileBodySize;size>=22f;size-=1f)
        {
            profileText.fontSize=size;
            Func<string,float> measure=value=>profileText.GetPreferredValues(value,32767f,32767f).x;
            wrapped=WrapMovementProfileWords(speech,width,measure);
            bool fits=true;
            foreach(string row in wrapped.Split('\n'))
                if(measure(row)>width){fits=false;break;}
            if(fits&&profileText.GetPreferredValues(wrapped,width,32767f).y<=height)break;
        }
        profileText.text=wrapped;
        profileText.maxVisibleCharacters=0;
        profileText.ForceMeshUpdate();
    }

    public static string MovementProfileHint(int lineIndex,bool lineFinished,bool auto,float distance)
    {
        if(lineIndex==0&&lineFinished&&distance<8f)return "마우스를 움직여 보세요";
        if(auto)return "자동 진행 · A 해제";
        if(lineIndex==0)return "클릭 / Space 다음 · A 자동";
        return lineFinished?"다음 ›":"";
    }

    private void ShowCheckpoint(int chapter)
    {
        checkpointOpen = true;
        storedTimeScale = Time.timeScale;
        storedAudioPause = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        pinoController.ExitGameplay();

        dialogueOverlay.SetActive(true);
        guideRoot.SetActive(false);
        dialogueOverlay.transform.SetAsLastSibling();
        nextButton.gameObject.SetActive(true);
        replayButton.gameObject.SetActive(false);
        songSelectButton.gameObject.SetActive(false);
        // Legacy checkpoint path has no story title or dialogue counter.
        bool previousDone = passed[chapter - 1];
        SetSpeaker(previousDone && chapter % 2 == 0 ? "루루" : "피노");
        string reaction = previousDone ? ChapterText(storyData != null ? storyData.chapterSuccess : null, ChapterSuccess, chapter - 1) :
            (storyData != null ? storyData.checkpointFailure : "조금 놓쳐도 괜찮아. 다음 곡에서 다시 시도할 수 있어.");
        dialogueText.text = RuruLocale.Translate(reaction) + "\n" + RuruLocale.Translate(ChapterText(storyData != null ? storyData.chapterLead : null, ChapterLead, chapter));
        RuruLocale.PrepareFont(dialogueText.font,dialogueText.text);
        RuruLocale.Bind(dialogueButtonLabel,"계속");
        UpdatePortrait();
        StartDialogueReveal();
    }

    private void ContinueAfterCheckpoint()
    {
        if (!checkpointOpen || resumingCheckpoint)
            return;
        StartCoroutine(ResumeAfterGuideClick());
    }

    private IEnumerator ResumeAfterGuideClick()
    {
        resumingCheckpoint = true;
        // Do not treat the UI "continue" click as a failed rhythm note.
        // The clock remains paused until the left/right mouse press
        // that activated the button is completely released.
        // Wait for a focused, neutral input frame before unfreezing the song.
        do
        {
            yield return null;
        }
        while (!Application.isFocused || Input.GetMouseButton(0) ||
            Input.GetMouseButton(1) || Mathf.Abs(Input.mouseScrollDelta.y) > .01f);

        RestoreGameplayClock();
        dialogueOverlay.SetActive(false);
        guideRoot.SetActive(true);
        pinoController.EnterGameplay();
        previousPinoPosition = pinoRect != null
            ? pinoRect.anchoredPosition : Vector2.zero;
        resumingCheckpoint = false;
    }

    private void RestoreGameplayClock()
    {
        if (!checkpointOpen)
            return;
        checkpointOpen = false;
        Time.timeScale = storedTimeScale;
        AudioListener.pause = storedAudioPause;
    }

    private void AdvanceClosing()
    {
        if (outroIndex + 1 < closingLines.Length)
        {
            string previous=closingLines[outroIndex].speaker;
            outroIndex++;
            if(previous!=closingLines[outroIndex].speaker||NeedsStoryCut(closingLines[outroIndex-1],closingLines[outroIndex]))StartCoroutine(dialogueTools.Cut(ShowClosingLine));
            else ShowClosingLine();
            return;
        }
        ShowClosingActions();
    }

    private void ShowClosingActions()
    {
        dialogueTools.StopAuto();
        dialogueTools.SetSkipAllowed(!CanExitPractice);
        nextButton.gameObject.SetActive(false);
        replayButton.gameObject.SetActive(true);
        songSelectButton.gameObject.SetActive(CanExitPractice);
    }

    private void ShowClosingLine()
    {
        StoryLine line = closingLines[outroIndex];
        SetSpeaker(line.speaker);
        bool allPassed = Array.TrueForAll(passed, value => value);
        string incomplete = storyData != null ? storyData.incompleteClosing :
            "…완벽하진 않았지만, 여기까지 해냈어. 다시 연습할 수도 있겠지.";
        RuruLocale.Render(dialogueText,outroIndex == 0 && !allPassed && !string.IsNullOrEmpty(incomplete)
            ? incomplete : line.text ?? "");
        RuruLocale.Bind(dialogueButtonLabel,outroIndex == closingLines.Length - 1 ? "마무리" : "다음");
        dialogueTools.Record(speakerText.text,dialogueText.text);
        ApplyStoryBackground(line, false);
        UpdatePortrait(line);
        StartDialogueReveal();
    }

    private static bool NeedsStoryCut(StoryLine previous, StoryLine current)
    {
        return previous.hideLeft!=current.hideLeft||previous.hideRight!=current.hideRight||previous.background!=current.background||previous.portraitPlacement!=current.portraitPlacement;
    }

    private void ApplyStoryBackground(StoryLine line, bool opening)
    {
        if (openingBackdrop == null) return;
        Sprite sprite = RuruDialogueLayout.StoryBackground(line,
            opening && storyData != null ? storyData.openingBackground : null);
        RuruDialogueLayout.ShowStoryBackdrop(openingBackdrop,sprite,opening);
    }


    // Dialogue is presented one letter at a time like a game conversation.
    // Clicking Next mid-line reveals that line immediately, without advancing
    // past information the player has not had a chance to read.
    private void StartDialogueReveal()
    {
        if (dialogueText == null) return;
        if (dialogueRevealRoutine != null)
        {
            StopCoroutine(dialogueRevealRoutine);
            dialogueRevealRoutine = null;
        }
        dialogueText.maxVisibleCharacters = 0;
        dialogueText.ForceMeshUpdate();
        if (string.IsNullOrEmpty(dialogueText.text) || dialogueText.textInfo.characterCount == 0)
        {
            dialogueText.maxVisibleCharacters = int.MaxValue;
            return;
        }
        dialogueRevealRoutine = StartCoroutine(RevealDialogueRoutine());
    }

    private bool FinishCurrentDialogueReveal()
    {
        if (dialogueRevealRoutine == null) return false;
        StopCoroutine(dialogueRevealRoutine);
        dialogueRevealRoutine = null;
        if (dialogueText != null)
            dialogueText.maxVisibleCharacters = int.MaxValue;
        return true;
    }

    private IEnumerator RevealDialogueRoutine()
    {
        dialogueText.ForceMeshUpdate();
        int visible = 0;
        int total = dialogueText.textInfo.characterCount;
        float timer = 0f;
        while (visible < total)
        {
            if(dialogueTools!=null&&dialogueTools.Busy){yield return null;continue;}
            timer += Time.unscaledDeltaTime;
            int before=visible;
            while (timer >= RuruDialogueLayout.SecondsPerCharacter && visible < total)
            {
                timer -= RuruDialogueLayout.SecondsPerCharacter;
                visible++;
                dialogueText.maxVisibleCharacters = visible;
            }
            RuruSfx.TypeCharacters(dialogueText,before,visible);
            yield return null;
        }
        dialogueText.maxVisibleCharacters = int.MaxValue;
        dialogueRevealRoutine = null;
    }

    private void UpdatePortrait(StoryLine line = null)
    {
        if (luluPortrait == null || pinoPortrait == null || speakerText == null) return;
        bool pinoSpeaking = activeSpeaker == "피노";
        int expression = 1;
        if (completed)
        {
            if (pinoSpeaking) expression = 2;
            else
            {
                bool allPassed = true;
                foreach (bool step in passed) allPassed &= step;
                expression = allPassed ? 3 : 0;
            }
        }
        else if (checkpointOpen)
        {
            bool success = currentChapter > 0 && passed[currentChapter - 1];
            expression = pinoSpeaking ? (success ? 2 : 0) : (success ? 3 : 0);
            if (pinoSpeaking && !success && currentChapter == 1) expression = 4;
        }
        if (line != null && line.expression >= 0) expression = line.expression;

        if (pinoSpeaking) pinoExpression=expression;
        else if (activeSpeaker == "루루") luluExpression=expression;
        UpdateActor(luluPortrait,conversationTheme!=null?conversationTheme.luluDialoguePortraits:null,luluExpression,!pinoSpeaking,
            line != null ? line.leftPortrait : null, line != null && line.hideLeft);
        UpdateActor(pinoPortrait,conversationTheme!=null?conversationTheme.pinoDialoguePortraits:null,pinoExpression,pinoSpeaking,
            line != null ? line.rightPortrait : null, line != null && line.hideRight);
        speakerText.color=RuruConsoleUI.Ink;
        dialogueText.color=RuruConsoleUI.Ink;
        RuruDialogueLayout.UpdateSpeakerNameplate(speakerText);
        RuruDialogueLayout.PlaceStoryPortraits(luluPortrait,pinoPortrait,line);
    }

    private static void UpdateActor(Image actor, Sprite[] sprites, int index, bool speaking, Sprite custom, bool hide)
    {
        if (actor == null) return;
        Sprite sprite = StorySceneController.Portrait(custom, sprites, index);
        actor.sprite=sprite;
        actor.gameObject.SetActive(!hide && sprite!=null);
        actor.color=speaking?Color.white:new Color(.68f,.64f,.73f,1f);
        actor.rectTransform.localScale=Vector3.one;
    }

    private void FinishTutorial(bool directPreview = false)
    {
        if (completed || changingScene)
            return;

        FinalizeChapter(currentChapter);
        completed = true;
        chartPlayer.StopChart();
        pinoController.ExitGameplay();
        if (bullets != null)
            bullets.enabled = false;

        allStepsPassed=Array.TrueForAll(passed,value=>value);
        SaveManager save = SaveManager.Instance;
        if (allStepsPassed && save != null && save.Data != null)
        {
            int unlockedBefore=RuruSfx.UnlockedCount();
            save.Data.tutorialCompleted = true;
            save.Save();
            if(!directPreview)RuruSfx.CheckUnlock(unlockedBefore);
        }

        guideRoot.SetActive(false);
        // Actual song end -> display power-off -> separate conversation.
        if (!directPreview && boot != null && boot.TryCloseForTutorial(ShowClosingDialogue))
            return;
        ShowClosingDialogue();
    }

    private void ShowClosingDialogue()
    {
        if (changingScene || dialogueOverlay == null) return;
        if(storyFreeReplay&&CanExitPractice)
        {
            GoToSongSelect();
            if(changingScene)return;
        }
        var background = dialogueOverlay.GetComponent<Image>();
        if (background != null)
        {
            Color color = background.color;
            color.a = 1f;
            background.color = color;
        }
        dialogueOverlay.SetActive(true);
        dialogueOverlay.transform.SetAsLastSibling();
        nextButton.interactable=true;
        nextButton.gameObject.SetActive(true);
        replayButton.gameObject.SetActive(false);
        songSelectButton.gameObject.SetActive(false);
        RuruLocale.Bind(dialogueButtonLabel,"다음");
        outroIndex = 0;
        // Practice separates the opening and closing story episodes.
        dialogueTools.BeginHistorySection();
        dialogueTools.SetSkipAllowed(true);
        if(storyFreeReplay)
        {
            SetSpeaker("");
            RuruDialogueLayout.UpdateSpeakerNameplate(speakerText);
            luluPortrait.gameObject.SetActive(false);
            pinoPortrait.gameObject.SetActive(false);
            if(openingBackdrop!=null)openingBackdrop.enabled=false;
            RuruLocale.Render(dialogueText,CanExitPractice?"곡 선택":"다시 연습");
            dialogueText.maxVisibleCharacters=int.MaxValue;
            ShowClosingActions();
            return;
        }
        if(!allStepsPassed)
        {
            SetSpeaker("루루");
            RuruLocale.Render(dialogueText,storyData!=null&&!string.IsNullOrWhiteSpace(storyData.incompleteClosing)?storyData.incompleteClosing:"…연습을 한 번 더 해 볼까.");
            var failureLine=new StoryLine{speaker="루루",expression=0,hideRight=true};
            ApplyStoryBackground(failureLine,false);
            UpdatePortrait(failureLine);
            dialogueTools.Record(speakerText.text,dialogueText.text);
            outroIndex=closingLines.Length;
            RuruLocale.Bind(dialogueButtonLabel,"다음");
            StartDialogueReveal();
        }
        else if (closingLines.Length > 0) ShowClosingLine();
        else
        {
            SetSpeaker("");
            dialogueText.text = "";
            dialogueText.maxVisibleCharacters = int.MaxValue;
            ShowClosingActions();
        }
    }

    public void RequestPracticeSkip()
    {
        if(changingScene||completed||!playStarted||enteringPractice||pinoController==null||pinoController.IsResumeCountingDown||
            (practiceSkipConfirm!=null&&practiceSkipConfirm.activeSelf)||practiceSkipGate.Locked)return;
        if(!movementPreludeActive)
        {
            if(!pinoController.IsPaused)pinoController.PauseGame();
            if(!pinoController.IsPaused)return;
        }
        if(!practiceSkipGate.TryAccept(.25f))return;
        if(movementPreludeActive) pinoController.SetTutorialFreeMovement(false);
        if(practiceSkipConfirm==null)
        {
            var stage=RuruConsoleUI.Stage(transform,"PracticeSkipStage");
            var overlay=RuruConsoleUI.Strip(stage,"PracticeSkipConfirm",0,0,1,1,new Color(.075f,.055f,.105f,.94f));
            overlay.raycastTarget=true;
            practiceSkipConfirm=stage.gameObject;
            var prompt=RuruConsoleUI.Region(overlay.transform,"Prompt",.23f,.28f,.77f,.74f);
            var art=prompt.gameObject.AddComponent<Image>();
            art.sprite=RuruSettingsPopLayout.Asset("01_ConfirmPanel");art.color=Color.white;art.raycastTarget=false;
            var question=RuruConsoleUI.Text(prompt,"Question","튜토리얼을 건너뛸까요?",.07f,.57f,.93f,.78f,48f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
            StyleTutorialText(question,48f,32f);
            var description=RuruConsoleUI.Text(prompt,"Description","연습을 생략하고 곡 선택으로 이동합니다.",.09f,.32f,.91f,.55f,32f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
            StyleTutorialText(description,32f,24f);
            description.enableWordWrapping=true;
            var yes=RuruDialogueLayout.Action(prompt,"Confirm","건너뛰기",.12f,.46f,ConfirmPracticeSkip,out var yesLabel);
            var no=RuruDialogueLayout.Action(prompt,"Cancel","취소",.54f,.88f,ClosePracticeSkip,out var noLabel);
            LayoutTutorialAction(yes,yesLabel,.12f,.46f,.105f,.275f,32f);
            LayoutTutorialAction(no,noLabel,.54f,.88f,.105f,.275f,32f);
            practiceSkipButtons=new[]{yes,no};
        }
        guideWasVisibleBeforeSkip=guideRoot!=null&&guideRoot.activeSelf;
        if(guideRoot!=null)guideRoot.SetActive(false);
        pinoController.SetPauseCoveredByConfirmation(true);
        RuruMenuFade.Open(practiceSkipConfirm);
        practiceSkipConfirm.transform.SetAsLastSibling();
        practiceSkipIndex=1;
        RuruDialogueTools.ShowKeyboardChoice(practiceSkipButtons,practiceSkipIndex);
        skipInputFrame=Time.frameCount;
    }

    private void ClosePracticeSkip()
    {
        if(practiceSkipConfirm==null||!practiceSkipConfirm.activeSelf||RuruMenuFade.IsClosing(practiceSkipConfirm)||!practiceSkipGate.TryAccept(.25f))return;
        RuruMenuFade.Close(practiceSkipConfirm,()=>{
            if(pinoController!=null)pinoController.SetPauseCoveredByConfirmation(false);
            if(guideRoot!=null)guideRoot.SetActive(guideWasVisibleBeforeSkip);
            if(movementPreludeActive) pinoController.SetTutorialFreeMovement(true);
            skipInputFrame=Time.frameCount;
        });
    }

    private void ConfirmPracticeSkip()
    {
        if(practiceSkipConfirm==null||!practiceSkipConfirm.activeSelf||RuruMenuFade.IsClosing(practiceSkipConfirm)||!practiceSkipGate.TryAccept(.25f))return;
        SkipEntireTutorial();
    }

    private void SkipEntireTutorial()
    {
        if(changingScene)return;
        // Do not run the after-tutorial story route or award a successful practice.
        changingScene=SceneLoadingTransition.Load(SongSelectScene);
        if(!changingScene)return;
        RuruSfx.StopErrorLine(this);
        var save=SaveManager.Instance;
        if(save!=null&&save.Data!=null&&!save.Data.tutorialCompleted)
        {
            int unlockedBefore=RuruSfx.UnlockedCount();
            save.Data.tutorialSkipped=true;
            save.Save();
            RuruSfx.CheckUnlock(unlockedBefore);
        }
    }

    private void GoToSongSelect()
    {
        if (changingScene || !CanExitPractice) return;
        changingScene = storyFreeReplay?SceneLoadingTransition.Load(SongSelectScene):StoryFlow.Load(StoryTrigger.AfterTutorial, SongSelectScene);
    }

    private void RepeatTutorial()
    {
        if (changingScene) return;
        retryPracticeOnly=true;
        if(storyFreeReplay)RequestStoryFreeReplay();
        changingScene = SceneLoadingTransition.Load(TutorialScene);
        if(!changingScene){retryPracticeOnly=false;RequestStoryFreeReplay(false);}
    }

    private void ShowLiveFeedback(string message, float duration)
    {
        feedbackMessage = RuruLocale.Translate(message);
        feedbackExpires = Time.unscaledTime + duration;
        UpdateGuide();
    }

    public const float PracticeGuideTextStart = .29f;

    private void UpdateGuide()
    {
        if(guideRoot==null)return;
        FitGuide();
        int chapter=Mathf.Clamp(currentChapter,0,5);
        bool good=currentChapter>=0&&(passed[chapter]||IsSuccessful(chapter));
        bool newChapter=presentedGuideChapter!=chapter;
        bool justPassed=!newChapter&&good&&!presentedGuideSuccess;
        presentedGuideChapter=chapter;
        presentedGuideSuccess=good;
        RuruLocale.Render(guideTitle,ChapterText(storyData!=null?storyData.chapterNames:null,ChapterNames,chapter));
        guideTitle.color=good?new Color32(27,100,82,255):RuruConsoleUI.Ink;
        // Remain action-first even after the criterion has been reached.
        RuruLocale.Render(guideBody,ChapterText(storyData!=null?storyData.chapterGuides:null,ChapterGuides,chapter));
        if(guideIcon!=null&&guideIconChapter!=chapter)
        {
            string[] icons={"T07_Guide_MouseMove","T08_Guide_LeftClick","T09_Guide_RightClick","T10_Guide_Wheel","T07_Guide_MouseMove",null};
            var sprite=icons[chapter]!=null?Resources.Load<Sprite>("RuruArt/UI/Tutorial/"+icons[chapter]):null;
            guideIcon.sprite=sprite;
            guideIcon.gameObject.SetActive(sprite!=null);
            // Reserve the same icon column even for the combined practice.
            float left=PracticeGuideTextStart;
            guideBody.rectTransform.anchorMin=new Vector2(left,.30f);
            guideBody.rectTransform.anchorMax=new Vector2(.95f,.64f);
            guideTitle.rectTransform.anchorMin=new Vector2(left,.66f);
            guideTitle.rectTransform.anchorMax=new Vector2(.95f,.82f);
            guideIconChapter=chapter;
        }
        // The guide is live during music. Only its child text/icon fades;
        // the occlusion group, positions, progression and input stay intact.
        if(newChapter)
        {
            RuruMenuFade.Reveal(guideTitle,.65f,.24f,0f);
            RuruMenuFade.Reveal(guideBody,.75f,.25f,.035f);
            RuruMenuFade.Reveal(guideIcon,.60f,.25f,0f);
        }
        else if(justPassed)RuruMenuFade.Reveal(guideTitle,.55f,.30f,0f);
    }

    private void BuildDialogue()
    {
        conversationTheme = Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        RectTransform screen = AddRect("TutorialConversation", transform,
            Vector2.zero, Vector2.one);
        dialogueOverlay = screen.gameObject;
        AddImage(screen, new Color(.075f, .055f, .105f, .57f), true);
        RectTransform stage = RuruConsoleUI.Stage(screen, "DialogueStage");
        openingBackdrop=RuruConsoleUI.Strip(stage,"OpeningStoryBackdrop",0f,0f,1f,1f,new Color32(36,27,52,255));
        openingBackdrop.preserveAspect=true;
        var actorStage=RuruDialogueLayout.PortraitStage(stage);

        // Original transparent character illustrations, not the gameplay cursor
        // or a flattened generated dialogue image.
        RectTransform left = AddRect("LuluPortrait",actorStage,new Vector2(.055f,-.48f),new Vector2(.475f,1f));
        luluPortrait=AddImage(left,Color.white,false);luluPortrait.preserveAspect=true;
        RectTransform right = AddRect("PinoPortrait",actorStage,new Vector2(.525f,-.48f),new Vector2(.945f,1f));
        pinoPortrait=AddImage(right,Color.white,false);pinoPortrait.preserveAspect=true;
        luluPortrait.gameObject.SetActive(false);pinoPortrait.gameObject.SetActive(false);

        TMP_Text sharedSpeaker,sharedBody,sharedNext;
        RectTransform panel = RuruDialogueLayout.Build(stage,out sharedSpeaker,out sharedBody);
        speakerText=(TextMeshProUGUI)sharedSpeaker;
        dialogueText=(TextMeshProUGUI)sharedBody;
        nextButton=RuruDialogueLayout.Action(panel,"NextDialogue","다음",.82f,.925f,NextDialogue,out sharedNext);
        dialogueButtonLabel=(TextMeshProUGUI)sharedNext;
        replayButton=RuruDialogueLayout.Action(panel,"RetryTutorial","다시 연습",.69f,.80f,()=>{if(dialogueTools!=null&&!dialogueTools.Busy&&dialogueTools.TryAcceptAction(.25f))RepeatTutorial();},out _);
        songSelectButton=RuruDialogueLayout.Action(panel,"LeaveTutorial","곡 선택",.82f,.925f,()=>{if(dialogueTools!=null&&!dialogueTools.Busy&&dialogueTools.TryAcceptAction(.25f))GoToSongSelect();},out _);

        dialogueTools=new RuruDialogueTools(panel,NextDialogue,SkipDialogue,SkipEntireTutorial);
        screen.SetAsLastSibling();
    }

    private void BuildGuide()
    {
        // Non-interactive, compact guidance; never change the gameplay CanvasScaler.
        RectTransform root = AddRect("TutorialGuide", transform, Vector2.right, Vector2.right);
        root.pivot = Vector2.right;
        root.sizeDelta = new Vector2(640f,176f);
        root.anchoredPosition = new Vector2(-64f,64f);
        guideRoot = root.gameObject;
        guideOcclusionGroup=root.gameObject.AddComponent<CanvasGroup>();
        var shade=AddRect("GuideShade",root,Vector2.zero,Vector2.one);
        var backing=AddImage(shade,Color.white,false);
        backing.sprite=Resources.Load<Sprite>("RuruArt/UI/Tutorial/T02_InstructionPanel");
        if(backing.sprite==null)backing.color=new Color(1f,.96f,.96f,1f);
        backing.type=Image.Type.Simple;
        var disc=AddImage(AddRect("GuideIconBacking",root,new Vector2(.032f,.095f),new Vector2(.208f,.82f)),Color.white,false);
        disc.sprite=Resources.Load<Sprite>("RuruArt/UI/Tutorial/T04_IconBacking");disc.preserveAspect=true;
        RectTransform iconArea=AddRect("ControlIcon",root,new Vector2(.048f,.15f),new Vector2(.192f,.765f));
        guideIcon=AddImage(iconArea,Color.white,false);
        guideIcon.preserveAspect=true;
        guideTitle=AddLabel(AddRect("ChapterTitle",root,new Vector2(.29f,.66f),new Vector2(.95f,.82f)),28f,RuruConsoleUI.Ink,TextAlignmentOptions.MidlineLeft);
        StyleTutorialText(guideTitle,28f,22f);
        guideBody=AddLabel(AddRect("ChapterDescription",root,new Vector2(.29f,.30f),new Vector2(.95f,.64f)),26f,RuruConsoleUI.Ink,TextAlignmentOptions.TopLeft);
        StyleTutorialText(guideBody,26f,21f);
        guideBody.enableWordWrapping=true;
        guideBody.wordSpacing=2f;
        guideBody.lineSpacing=2f;
        var skipGuide=RuruDialogueLayout.Action(root,"PracticeSkip","스킵",.65f,.95f,RequestPracticeSkip,out var skipLabel);
        LayoutTutorialAction(skipGuide,skipLabel,.65f,.95f,.10f,.29f,23f);
        FitGuide();
        // The power mask is inside HUDLayer. Place the practice guide below
        // that layer so it opens with the playfield rather than over black.
        Transform hudLayer = transform.Find("HUDLayer");
        if (hudLayer != null) root.SetSiblingIndex(hudLayer.GetSiblingIndex());
        else root.SetAsLastSibling();
    }

    // Local styling only: do not modify other scenes or shared font materials.
    private static void StyleTutorialText(TMP_Text label,float size,float minimum)
    {
        label.fontStyle=FontStyles.Normal;
        label.fontWeight=FontWeight.Regular;
        label.enableVertexGradient=false;
        label.enableAutoSizing=true;
        label.fontSize=size;
        label.fontSizeMin=minimum;
        label.fontSizeMax=size;
        label.characterSpacing=0f;
        label.margin=Vector4.zero;
        label.overflowMode=TextOverflowModes.Overflow;
        var mat=label.fontMaterial;
        if(mat!=null)
        {
            if(mat.HasProperty("_FaceDilate"))mat.SetFloat("_FaceDilate",0f);
            if(mat.HasProperty("_OutlineWidth"))mat.SetFloat("_OutlineWidth",0f);
            mat.DisableKeyword("OUTLINE_ON");
            mat.DisableKeyword("UNDERLAY_ON");
            mat.DisableKeyword("UNDERLAY_INNER");
            mat.DisableKeyword("GLOW_ON");
        }
        label.UpdateMeshPadding();
        label.SetMaterialDirty();
    }

    private static void LayoutTutorialAction(Button button,TMP_Text label,float l,float r,float b,float t,float size)
    {
        var rt=(RectTransform)button.transform;
        rt.anchorMin=new Vector2(l,b);
        rt.anchorMax=new Vector2(r,t);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        var key=button.transform.Find("ShortcutKey") as RectTransform;
        label.rectTransform.anchorMin=new Vector2(.13f,.12f);
        label.rectTransform.anchorMax=new Vector2(key!=null?.60f:.82f,.88f);
        label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
        label.alignment=TextAlignmentOptions.Center;
        StyleTutorialText(label,size,size*.76f);
        if(key!=null)
        {
            key.anchorMin=new Vector2(.63f,.18f);
            key.anchorMax=new Vector2(.83f,.82f);
            key.offsetMin=key.offsetMax=Vector2.zero;
            var keyText=key.GetComponentInChildren<TMP_Text>(true);
            if(keyText!=null)StyleTutorialText(keyText,21f,16f);
        }
    }

    private void FitGuide()
    {
        if(guideRoot==null||gameplayCanvas==null)return;
        var canvas=gameplayCanvas.rootCanvas;
        var viewport=canvas.pixelRect;
        float fit=RuruPauseMenuVisual.CalculateFitScale(viewport.width,viewport.height,canvas.scaleFactor);
        var rect=guideRoot.transform as RectTransform;
        rect.localScale=new Vector3(fit,fit,1f);
        rect.anchoredPosition=new Vector2(-64f*fit,64f*fit);
    }

    private static bool HasBorders(Sprite sprite)
    {
        if (sprite == null) return false;
        Vector4 border = sprite.border;
        return border.x > 0f || border.y > 0f ||
               border.z > 0f || border.w > 0f;
    }

    private static RectTransform AddRect(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject obj = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Image AddImage(RectTransform rect, Color color, bool blocksInput)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = blocksInput;
        return image;
    }

    private TextMeshProUGUI AddLabel(RectTransform rect,
        float size, Color color, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label =
            rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (gameFont != null)
            label.font = gameFont;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .72f;
        label.fontSizeMax = size;
        label.color = color;
        label.alignment = alignment;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private Button CreateButton(string name, Transform parent,
        Vector2 min, Vector2 max, string caption,
        UnityEngine.Events.UnityAction action,
        out TextMeshProUGUI captionLabel)
    {
        RectTransform rect = AddRect(name, parent, min, max);
        Image image = AddImage(rect,
            new Color(.36f, .28f, .44f, 1f), true);
        bool primary = name=="NextDialogue" || name=="LeaveTutorial";
        Sprite buttonArt = primary?RuruConsoleUI.MainKey:RuruConsoleUI.AltKey;
        if (buttonArt != null)
        {
            image.sprite = buttonArt;
            image.type = HasBorders(buttonArt)
                ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
        }
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.95f,.91f,1f,1f);
        colors.pressedColor = new Color(.82f,.76f,.92f,1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(.67f,.64f,.70f,.45f);
        button.colors = colors;
        button.onClick.AddListener(action);
        RectTransform textRect = AddRect("Label", rect,
            new Vector2(.02f, .02f), new Vector2(.98f, .98f));
        captionLabel = AddLabel(textRect, 22f,
            primary?RuruConsoleUI.Ink:RuruConsoleUI.Paper,
            TextAlignmentOptions.Center);
        RuruLocale.Bind(captionLabel,caption);
        return button;
    }
}
