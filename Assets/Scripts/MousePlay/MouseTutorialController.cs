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

    private static readonly float[] ChapterBeats = { 0f, 16f, 41f, 68f, 102f, 132f, 178f };
    private static readonly string[] ChapterNames =
    {
        "피노 움직이기", "왼쪽 클릭", "오른쪽 클릭",
        "마우스 휠", "탄막 피하기", "실전 연습"
    };
    // Short, action-first instructions. The current action always remains visible
    // beside the play field while the dialogue window is closed.
    private static readonly string[] ChapterGuides =
    {
        "마우스를 움직이면 피노가 따라와.",
        "L 노트의 두 원이 겹치면 왼쪽 클릭!",
        "R 노트의 두 원이 겹치면 오른쪽 클릭!",
        "W 노트는 휠을 돌려 시작해. 끝날 때까지 계속 돌려 줘.",
        "붉은 탄막은 피해야 해. 마우스를 움직여 봐.",
        "노트를 맞히면서 붉은 탄막도 피해 봐."
    };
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
        "이번엔 W 노트. 휠을 돌려 시작하고 끝까지 돌려 줘.",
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
    }

    private MouseBootSequenceUI boot;
    private MouseModeChartPlayer chartPlayer;
    private MouseModeBulletDirector bullets;
    private PinoMouseCursorUI pinoController;
    private RectTransform pinoRect;
    private Canvas gameplayCanvas;
    private TMP_FontAsset gameFont;

    private GameObject dialogueOverlay;
    private GameObject guideRoot;
    private TextMeshProUGUI speakerText;
    private TextMeshProUGUI dialogueText;
    private RuruDialogueTools dialogueTools;
    private static bool retryPracticeOnly;
    private bool allStepsPassed;
    private bool enteringPractice;
    private bool CanExitPractice => allStepsPassed || (SaveManager.Instance!=null && SaveManager.Instance.Data!=null && SaveManager.Instance.Data.tutorialCompleted);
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
    private TextMeshProUGUI guideProgress;
    private TextMeshProUGUI guideDetail;
    private Image guideIcon;
    private Image guideProgressTrack;
    private Image guideProgressFill;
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
        if(retryPracticeOnly){retryPracticeOnly=false;ShowOpening();SkipOpening();}
        else ShowOpening();
    }

    private void OnDestroy()
    {
        if (checkpointOpen)
            RestoreGameplayClock();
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

    private void Update()
    {
        if(dialogueTools!=null)dialogueTools.Tick(dialogueOverlay.activeSelf,dialogueRevealRoutine==null,nextButton.gameObject.activeSelf);
        if (!playStarted || completed || changingScene || checkpointOpen ||
            chartPlayer == null || !chartPlayer.IsChartPlaying ||
            boot == null || !boot.IsGameplayStarted ||
            pinoController == null || pinoController.IsPaused)
            return;

        float songTime = chartPlayer.SongElapsedSeconds;
        MouseModeChartData chart = chartPlayer.ActiveChartAsset.data;
        if (songTime >= MouseModeChartTiming.BeatToSeconds(chart, ChapterBeats[6]))
        {
            FinishTutorial();
            return;
        }

        int chapter = 0;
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
                "좋아! 이제 끝점까지 계속 휠을 돌려 줘.", 1.4f);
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

        // Only full wheel gestures count. The last chapter needs all three input families.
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
                            chartPlayer.ActiveChartAsset.data, 126f) &&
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
        speakerText.text = line.speaker ?? "";
        dialogueText.text = line.text ?? "";
        dialogueTools.Record(speakerText.text,dialogueText.text);
        dialogueButtonLabel.text =
            introIndex == openingLines.Length - 1 ? "연습 시작" : "다음";
        ApplyStoryBackground(line, true);
        UpdatePortrait(line);
        StartDialogueReveal();
    }

    private void NextDialogue()
    {
        if (changingScene || enteringPractice || (dialogueTools!=null&&dialogueTools.Busy))
            return;
        if (FinishCurrentDialogueReveal())
            return;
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
        dialogueTools.StopAuto();
        dialogueTools.SetSkipAllowed(false);
        nextButton.interactable=false;
        do {yield return null;} while(!Application.isFocused||Input.GetMouseButton(0)||Input.GetMouseButton(1)||Mathf.Abs(Input.mouseScrollDelta.y)>.01f);
        // Switch under the opaque mask, then let the existing boot effect reveal gameplay.
        yield return StartCoroutine(dialogueTools.Cut(BeginPractice,false));
        enteringPractice=false;
    }

    private void BeginPractice()
    {
        dialogueOverlay.SetActive(false);
        guideRoot.SetActive(true);
        playStarted = true;
        if(openingBackdrop!=null) openingBackdrop.enabled=false;
        boot.enabled = true;
        UpdateGuide();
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
        speakerText.text = previousDone && chapter % 2 == 0 ? "루루" : "피노";
        string reaction = previousDone ? ChapterText(storyData != null ? storyData.chapterSuccess : null, ChapterSuccess, chapter - 1) :
            (storyData != null ? storyData.checkpointFailure : "조금 놓쳐도 괜찮아. 다음 곡에서 다시 시도할 수 있어.");
        dialogueText.text = reaction + "\n" + ChapterText(storyData != null ? storyData.chapterLead : null, ChapterLead, chapter);
        dialogueButtonLabel.text = "계속";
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
        nextButton.gameObject.SetActive(false);
        replayButton.gameObject.SetActive(true);
        songSelectButton.gameObject.SetActive(CanExitPractice);
    }

    private void ShowClosingLine()
    {
        StoryLine line = closingLines[outroIndex];
        speakerText.text = line.speaker ?? "";
        bool allPassed = Array.TrueForAll(passed, value => value);
        string incomplete = storyData != null ? storyData.incompleteClosing :
            "…완벽하진 않았지만, 여기까지 해냈어. 다시 연습할 수도 있겠지.";
        dialogueText.text = outroIndex == 0 && !allPassed && !string.IsNullOrEmpty(incomplete)
            ? incomplete : line.text ?? "";
        dialogueButtonLabel.text = outroIndex == closingLines.Length - 1 ? "마무리" : "다음";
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
        openingBackdrop.sprite = sprite;
        openingBackdrop.color = sprite != null ? Color.white : new Color32(36,27,52,255);
        openingBackdrop.enabled = opening || sprite != null;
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
            timer += Time.unscaledDeltaTime;
            while (timer >= RuruDialogueLayout.SecondsPerCharacter && visible < total)
            {
                timer -= RuruDialogueLayout.SecondsPerCharacter;
                visible++;
                dialogueText.maxVisibleCharacters = visible;
            }
            yield return null;
        }
        dialogueText.maxVisibleCharacters = int.MaxValue;
        dialogueRevealRoutine = null;
    }

    private void UpdatePortrait(StoryLine line = null)
    {
        if (luluPortrait == null || pinoPortrait == null || speakerText == null) return;
        bool pinoSpeaking = speakerText.text == "피노";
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
        else if (speakerText.text == "루루") luluExpression=expression;
        UpdateActor(luluPortrait,conversationTheme!=null?conversationTheme.luluDialoguePortraits:null,luluExpression,!pinoSpeaking,
            line != null ? line.leftPortrait : null, line != null && line.hideLeft);
        UpdateActor(pinoPortrait,conversationTheme!=null?conversationTheme.pinoDialoguePortraits:null,pinoExpression,pinoSpeaking,
            line != null ? line.rightPortrait : null, line != null && line.hideRight);
        speakerText.color = pinoSpeaking ? RuruConsoleUI.Mint : RuruConsoleUI.Lilac;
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

    private void FinishTutorial()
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
            save.Data.tutorialCompleted = true;
            save.Save();
        }

        dialogueOverlay.SetActive(true);
        guideRoot.SetActive(false);
        nextButton.interactable=true;
        nextButton.gameObject.SetActive(true);
        replayButton.gameObject.SetActive(false);
        songSelectButton.gameObject.SetActive(false);
        dialogueButtonLabel.text = "다음";
        outroIndex = 0;
        dialogueTools.SetSkipAllowed(false);
        if(!allStepsPassed)
        {
            speakerText.text="루루";
            dialogueText.text=storyData!=null&&!string.IsNullOrWhiteSpace(storyData.incompleteClosing)?storyData.incompleteClosing:"…연습을 한 번 더 해 볼까.";
            var failureLine=new StoryLine{speaker="루루",expression=0,hideRight=true};
            ApplyStoryBackground(failureLine,false);
            UpdatePortrait(failureLine);
            dialogueTools.Record(speakerText.text,dialogueText.text);
            outroIndex=closingLines.Length;
            dialogueButtonLabel.text="다음";
            StartDialogueReveal();
        }
        else if (closingLines.Length > 0) ShowClosingLine();
        else
        {
            speakerText.text = "";
            dialogueText.text = "";
            dialogueText.maxVisibleCharacters = int.MaxValue;
            ShowClosingActions();
        }
    }

    private void GoToSongSelect()
    {
        if (changingScene || !CanExitPractice) return;
        changingScene = StoryFlow.Load(StoryTrigger.AfterTutorial, SongSelectScene);
    }

    private void RepeatTutorial()
    {
        if (changingScene) return;
        retryPracticeOnly=true;
        changingScene = SceneLoadingTransition.Load(TutorialScene);
        if(!changingScene)retryPracticeOnly=false;
    }

    private void ShowLiveFeedback(string message, float duration)
    {
        feedbackMessage = message;
        feedbackExpires = Time.unscaledTime + duration;
        UpdateGuide();
    }

    private float ChapterProgress(int chapter)
    {
        if (chapter < 0 || chapter >= passed.Length) return 0f;
        if (passed[chapter] || IsSuccessful(chapter)) return 1f;
        if (chapter == 0) return Mathf.Clamp01(distanceMoved[0] / 110f);
        if (chapter <= 3) return Mathf.Clamp01(noteSuccesses[chapter]);
        if (chapter == 5)
            return Mathf.Min(MixedInputCount() / 3f,
                Mathf.Clamp01(distanceMoved[5] / 60f));
        if (chartPlayer == null || chartPlayer.ActiveChartAsset == null)
            return Mathf.Clamp01(distanceMoved[4] / 100f);
        MouseModeChartData data = chartPlayer.ActiveChartAsset.data;
        float from = (float)MouseModeChartTiming.BeatToSeconds(data, 102f);
        float to = (float)MouseModeChartTiming.BeatToSeconds(data, 126f);
        float time = Mathf.InverseLerp(from, to, chartPlayer.SongElapsedSeconds);
        return Mathf.Min(time, Mathf.Clamp01(distanceMoved[4] / 100f));
    }

    private int MixedInputCount()
    {
        return (mixedInputMask & 1) + ((mixedInputMask >> 1) & 1) + ((mixedInputMask >> 2) & 1);
    }

    private string ChapterProgressDetail(int chapter)
    {
        switch (chapter)
        {
            case 0: return "마우스로 자유롭게 이동";
            case 1:
            case 2:
            case 3: return "성공  " + Mathf.Min(1, noteSuccesses[chapter]) + " / 1";
            case 4: return "회피 진행  " +
                Mathf.FloorToInt(ChapterProgress(chapter) * 100f) + "%";
            case 5: return "조작 종류  " + MixedInputCount() + " / 3";
            default: return "";
        }
    }

    private void UpdateGuide()
    {
        if (guideRoot == null) return;
        FitGuide();
        if (currentChapter < 0)
        {
            guideTitle.text = "훈련 준비";
            guideBody.text = "READY 신호 뒤에 마우스를 움직여 봐.";
            guideProgress.text = "01 / 06   ·   준비";
            guideDetail.text = "";
            if (guideProgressFill != null) guideProgressFill.fillAmount = 0f;
            if (guideIcon != null && guideIconChapter < 0)
            {
                Sprite ready = Resources.Load<Sprite>(
                    "RuruArt/Tutorial/Guide_MouseMove");
                guideIcon.sprite = ready;
                guideIcon.gameObject.SetActive(ready != null);
            }
            return;
        }

        bool good = passed[currentChapter] || IsSuccessful(currentChapter);
        string chapterName = ChapterText(storyData != null ? storyData.chapterNames : null, ChapterNames, currentChapter);
        guideTitle.text = good ? "완료  ·  " + chapterName : chapterName;
        guideProgress.text = (currentChapter + 1).ToString("00") +
            " / 06   ·   " + (good ? "완료" : "연습 중");

        bool temporary = !good && !string.IsNullOrEmpty(feedbackMessage) &&
            Time.unscaledTime < feedbackExpires;
        guideBody.text = good
            ? ChapterText(storyData != null ? storyData.chapterSuccess : null, ChapterSuccess, currentChapter)
            : temporary ? feedbackMessage
            : ChapterText(storyData != null ? storyData.chapterGuides : null, ChapterGuides, currentChapter);
        guideDetail.text = good ? "" : ChapterProgressDetail(currentChapter);
        if (guideProgressFill != null)
        {
            guideProgressFill.fillAmount = ChapterProgress(currentChapter);
            guideProgressFill.color = good ?
                RuruConsoleUI.Mint : RuruConsoleUI.Lilac;
        }
        if (guideIcon != null && guideIconChapter != currentChapter)
        {
            string[] icons = { "Guide_MouseMove", "Guide_LeftClick",
                "Guide_RightClick", "Guide_Wheel", "Guide_MouseMove", null };
            Sprite iconSprite = icons[currentChapter] != null ? Resources.Load<Sprite>(
                "RuruArt/Tutorial/" + icons[currentChapter]) : null;
            guideIcon.sprite = iconSprite;
            guideIcon.gameObject.SetActive(iconSprite != null);
            RectTransform bodyRect = guideBody.rectTransform;
            bodyRect.anchorMin = new Vector2(iconSprite != null ? .27f : .075f, .23f);
            bodyRect.anchorMax = new Vector2(.94f, .67f);
            bodyRect.offsetMin = Vector2.zero;
            bodyRect.offsetMax = Vector2.zero;
            guideIconChapter = currentChapter;
        }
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
        replayButton=RuruDialogueLayout.Action(panel,"RetryTutorial","다시 연습",.69f,.80f,RepeatTutorial,out _);
        songSelectButton=RuruDialogueLayout.Action(panel,"LeaveTutorial","곡 선택",.82f,.925f,GoToSongSelect,out _);

        dialogueTools=new RuruDialogueTools(panel,NextDialogue,SkipOpening);
        screen.SetAsLastSibling();
    }

    private void BuildGuide()
    {
        // Non-interactive, compact guidance; never change the gameplay CanvasScaler.
        RectTransform root = AddRect("TutorialGuide", transform, Vector2.right, Vector2.right);
        root.pivot = Vector2.right;
        root.sizeDelta = new Vector2(384f,184f);
        root.anchoredPosition = new Vector2(-64f,64f);
        guideRoot = root.gameObject;
        var shade=AddRect("GuideShade",root,new Vector2(-.14f,-.10f),new Vector2(1f+64f/384f,1.10f));
        var backing=AddImage(shade,Color.white,false);
        backing.sprite=Resources.Load<Sprite>("RuruArt/UI/TutorialGuideShade");
        if(backing.sprite==null)backing.color=new Color(.10f,.08f,.15f,.80f);
        backing.type=Image.Type.Simple;

        RectTransform iconArea=AddRect("ControlIcon",root,new Vector2(.045f,.30f),new Vector2(.235f,.70f));
        guideIcon=AddImage(iconArea,Color.white,false);
        guideIcon.preserveAspect=true;

        guideProgress=AddLabel(AddRect("ChapterIndex",root,new Vector2(.27f,.87f),new Vector2(.94f,.99f)),
            17f,RuruConsoleUI.Lilac,TextAlignmentOptions.MidlineLeft);
        guideTitle=AddLabel(AddRect("ChapterTitle",root,new Vector2(.27f,.69f),new Vector2(.94f,.86f)),
            24f,RuruDialogueLayout.Cream,TextAlignmentOptions.MidlineLeft);
        guideBody=AddLabel(AddRect("ChapterDescription",root,new Vector2(.27f,.23f),new Vector2(.94f,.67f)),
            20f,RuruDialogueLayout.Cream,TextAlignmentOptions.TopLeft);
        guideBody.enableWordWrapping=true;
        guideBody.fontSizeMin=17f;
        guideDetail=AddLabel(AddRect("ChapterDetail",root,new Vector2(.27f,.095f),new Vector2(.94f,.22f)),
            16f,RuruConsoleUI.Lilac,TextAlignmentOptions.MidlineLeft);
        foreach(var label in new TMP_Text[]{guideProgress,guideTitle,guideBody,guideDetail})RuruDialogueLayout.Space(label);
        // Preserve actual progress display without an extra framed card.
        var track=AddRect("LessonProgressTrack",root,new Vector2(.27f,.04f),new Vector2(.94f,.065f));
        guideProgressTrack=AddImage(track,new Color(.31f,.24f,.41f,1f),false);
        var fill=AddRect("LessonProgressFill",track,Vector2.zero,Vector2.one);
        guideProgressFill=AddImage(fill,RuruConsoleUI.Lilac,false);
        guideProgressFill.type=Image.Type.Filled;
        guideProgressFill.fillMethod=Image.FillMethod.Horizontal;
        guideProgressFill.fillOrigin=(int)Image.OriginHorizontal.Left;
        guideProgressFill.fillAmount=0f;
        FitGuide();
        root.SetAsLastSibling();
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
        captionLabel.text = caption;
        return button;
    }
}
