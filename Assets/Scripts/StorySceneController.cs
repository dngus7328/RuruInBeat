using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class StorySceneController : MonoBehaviour
{
    [Header("직접 씬을 실행할 때 재생할 스토리")]
    [SerializeField] private StoryData previewStory;
    [SerializeField] private string directExitScene = "SongSelectScene";
    [Header("스토리 화면 UI (Hierarchy에서 직접 수정 가능)")]
    [SerializeField] private Canvas storyCanvas;
    [SerializeField] private Image background, leftPortrait, rightPortrait;
    [SerializeField] private TMP_Text titleLabel, speakerLabel, bodyLabel, nextLabel;
    [SerializeField] private Button nextButton;
    [SerializeField] private AudioSource musicSource, soundSource;

    private StoryData story;
    private StoryData editorPreview;
    private RuruOriginalUITheme theme;
    private int index, visible, total;
    private int leftExpression = 1, rightExpression = 1;
    private float elapsed;
    private bool leaving, finished;
    private bool routed;
    private RuruDialogueTools dialogueTools;

    private void Start()
    {
        if (storyCanvas == null) BuildUI();
        if (background == null || leftPortrait == null || rightPortrait == null ||
            titleLabel == null || speakerLabel == null || bodyLabel == null ||
            nextLabel == null || nextButton == null)
        {
            Debug.LogError("[Story] UI 연결 누락. StorySceneController의 Inspector를 확인하세요.");
            StoryFlow.Leave(directExitScene);
            return;
        }
        theme = Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        titleLabel.gameObject.SetActive(false);
        dialogueTools=new RuruDialogueTools((RectTransform)nextButton.transform.parent,Next,SkipStory);
        RuruDialogueLayout.AddShortcutHint(nextButton,nextLabel,"ENTER");
        nextButton.onClick.AddListener(Next);
        routed = StoryFlow.HasRoute;
        StoryData selected = routed ? StoryFlow.Current.story : previewStory;
        // Direct editor preview only: reuse authored tutorial dialogue without adding
        // a story route or modifying completion data.
        if(selected==null&&!routed&&Application.isEditor)
        {
            var tutorial=Resources.Load<TutorialStoryData>("TutorialStory");
            if(tutorial!=null&&tutorial.opening!=null)
            {
                editorPreview=ScriptableObject.CreateInstance<StoryData>();
                editorPreview.title=tutorial.openingTitle;
                editorPreview.background=tutorial.openingBackground;
                editorPreview.lines=tutorial.opening;
                editorPreview.secondsPerCharacter=RuruDialogueLayout.SecondsPerCharacter;
                selected=editorPreview;
            }
        }
        Begin(selected);
    }

    private void OnDestroy()
    {
        if (nextButton != null) nextButton.onClick.RemoveListener(Next);
        if(editorPreview!=null)Destroy(editorPreview);
    }

    private void Begin(StoryData data)
    {
        story = data;
        dialogueTools.BeginHistorySection();
        index = 0;
        leftExpression = rightExpression = 1;
        finished = false;
        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource.clip = story != null ? story.music : null;
            if (musicSource.clip != null) musicSource.Play();
        }
        if (soundSource != null) soundSource.Stop();
        if (story == null || !story.HasLines)
        {
            titleLabel.text = "STORY";
            speakerLabel.text = "";
            bodyLabel.text = "스토리 데이터가 비어 있습니다.";
            bodyLabel.maxVisibleCharacters = int.MaxValue;
            nextLabel.text = "돌아가기";
            leftPortrait.enabled = rightPortrait.enabled = false;
            background.sprite = null;
            background.color = RuruConsoleUI.Ink;
            total = visible = 0;
            finished = true;
            dialogueTools.SetSkipAllowed(false);
            return;
        }
        SkipNullLines();
        ShowLine();
    }

    private void SkipNullLines()
    {
        while (index < story.lines.Length && story.lines[index] == null) index++;
    }

    private void ShowLine()
    {
        var line = story.lines[index];
        // Title and line numbers are authoring data, not visible story UI.
        speakerLabel.text = line.speaker ?? "";
        dialogueTools.Record(speakerLabel.text,line.text);
        speakerLabel.color = line.speaker == "피노" ? RuruConsoleUI.Mint : RuruConsoleUI.Lilac;
        bodyLabel.maxVisibleCharacters = int.MaxValue;
        bodyLabel.text = line.text ?? "";
        bodyLabel.ForceMeshUpdate();
        total = bodyLabel.textInfo.characterCount;
        elapsed = 0;
        visible = story.secondsPerCharacter <= 0 ? total : 0;
        bodyLabel.maxVisibleCharacters = visible;
        bool lulu = line.speaker == "루루", pino = line.speaker == "피노";
        if (line.expression >= 0)
        {
            if (lulu) leftExpression = line.expression;
            if (pino) rightExpression = line.expression;
        }
        SetPortrait(leftPortrait, line.leftPortrait, theme != null ? theme.luluDialoguePortraits : null,
            leftExpression, line.hideLeft, !pino);
        SetPortrait(rightPortrait, line.rightPortrait, theme != null ? theme.pinoDialoguePortraits : null,
            rightExpression, line.hideRight, !lulu);
        RuruDialogueLayout.PlaceStoryPortraits(leftPortrait,rightPortrait,line);
        RuruDialogueLayout.ShowStoryBackdrop(background,RuruDialogueLayout.StoryBackground(line,story.background),true);
        bool more = false;
        for (int i = index + 1; i < story.lines.Length; i++)
            if (story.lines[i] != null) { more = true; break; }
        nextLabel.text = more ? "다음" : "마무리";
        if (soundSource != null)
        {
            soundSource.Stop();
            if (line.sound != null) soundSource.PlayOneShot(line.sound);
        }
    }

    public static Sprite Portrait(Sprite custom, Sprite[] common, int expression)
    {
        if (custom != null) return custom;
        if (common == null || common.Length == 0) return null;
        if (expression >= 0 && expression < common.Length && common[expression] != null)
            return common[expression];
        return common[Mathf.Min(1, common.Length - 1)];
    }

    private static void SetPortrait(Image image, Sprite custom, Sprite[] common, int expression,
        bool hide, bool active)
    {
        image.sprite = Portrait(custom, common, expression);
        image.enabled = !hide && image.sprite != null;
        image.color = active ? Color.white : new Color(.68f,.64f,.73f,1f);
    }

    private void Update()
    {
        if (leaving) return;
        if(dialogueTools!=null){dialogueTools.HandleEscape(!finished || dialogueTools.Busy || RuruDialogueTools.SubmitPressed() || Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.A));dialogueTools.Tick(true,visible>=total,!finished);}
        var save = SaveManager.Instance;
        if (save != null && save.Data != null)
        {
            if (musicSource != null) musicSource.volume = Mathf.Clamp01(save.Data.masterVolume * save.Data.musicVolume);
            if (soundSource != null) soundSource.volume = Mathf.Clamp01(save.Data.masterVolume * save.Data.sfxVolume);
        }
        if (story == null || finished || visible >= total || (dialogueTools!=null&&dialogueTools.Busy)) return;
        elapsed += Time.unscaledDeltaTime;
        float step = Mathf.Max(.001f, story.secondsPerCharacter);
        int count = Mathf.Min(total - visible, Mathf.FloorToInt(elapsed / step));
        if (count == 0) return;
        elapsed -= count * step;
        visible += count;
        bodyLabel.maxVisibleCharacters = visible;
    }

    public void Next()
    {
        if (leaving || SceneLoadingTransition.IsLoading || (dialogueTools!=null&&dialogueTools.Busy)) return;
        if (dialogueTools != null && !dialogueTools.TryAcceptAction()) return;
        AdvanceCore();
    }

    private void AdvanceCore()
    {
        if (leaving || SceneLoadingTransition.IsLoading || (dialogueTools!=null&&dialogueTools.Busy)) return;
        if (visible < total)
        {
            visible = total;
            bodyLabel.maxVisibleCharacters = total;
            return;
        }
        if (!finished && story != null && story.HasLines)
        {
            var previous=story.lines[index];
            index++;
            SkipNullLines();
            if (index < story.lines.Length)
            {
                var current=story.lines[index];
                if(previous.hideLeft!=current.hideLeft||previous.hideRight!=current.hideRight||previous.portraitPlacement!=current.portraitPlacement||RuruDialogueLayout.StoryBackground(previous,story.background)!=RuruDialogueLayout.StoryBackground(current,story.background))
                    StartCoroutine(dialogueTools.Cut(ShowLine));
                else ShowLine();
                return;
            }
            finished = true;
            if (routed)
            {
                StoryData next = StoryFlow.FinishCurrent();
                if (next != null) { Begin(next); return; }
            }
        }
        leaving = StoryFlow.Leave(directExitScene);
    }

    private void SkipStory()
    {
        if(leaving||finished||dialogueTools.Busy)return;
        dialogueTools.StopAuto();
        index=story.lines.Length-1;
        while(index>0&&story.lines[index]==null)index--;
        visible=total;
        // A confirmed skip already consumed its input.
        AdvanceCore();
    }

    // Also invoked by the editor command to create a persistent, editable hierarchy.
    public void BuildUI()
    {
        if (storyCanvas != null) return;
        var canvasObject = new GameObject("StoryCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        storyCanvas = canvasObject.GetComponent<Canvas>();
        storyCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.matchWidthOrHeight = .5f;
        if (GetComponentInChildren<EventSystem>(true) == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetParent(transform, false);
        }
        if (GetComponentInChildren<Camera>(true) == null)
        {
            var cameraObject = new GameObject("StoryCamera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform, false);
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RuruConsoleUI.Ink;
            camera.orthographic = true;
            camera.cullingMask = 0;
        }
        var stage = RuruConsoleUI.Stage(storyCanvas.transform, "StoryStage");
        background = RuruConsoleUI.Strip(stage,"Background",0,0,1,1,RuruConsoleUI.Ink);
        background.preserveAspect=true;
        var actors=RuruDialogueLayout.PortraitStage(stage);
        leftPortrait=RuruConsoleUI.Strip(actors,"LeftPortrait",.055f,-.48f,.475f,1f,Color.white);
        rightPortrait=RuruConsoleUI.Strip(actors,"RightPortrait",.525f,-.48f,.945f,1f,Color.white);
        leftPortrait.preserveAspect=rightPortrait.preserveAspect=true;
        leftPortrait.enabled=rightPortrait.enabled=false;
        titleLabel=RuruConsoleUI.Text(stage,"StoryTitle","STORY",.065f,.935f,.935f,.975f,22f,RuruConsoleUI.Paper);
        RuruDialogueLayout.Space(titleLabel);
        var panel=RuruDialogueLayout.Build(stage,out speakerLabel,out bodyLabel);
        nextButton=RuruDialogueLayout.Action(panel,"NextDialogue","다음",.82f,.925f,null,out nextLabel);
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        soundSource = gameObject.AddComponent<AudioSource>();
        soundSource.playOnAwake = false;
    }
}
