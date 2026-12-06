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

    public const string DefaultMusicResource = "스토리씬BGM";
    private AudioClip defaultMusic;
    private float musicFade;
    private StoryData story;
    private StoryData editorPreview;
    private RuruOriginalUITheme theme;
    private int index, visible, total;
    private int leftExpression = 1, rightExpression = 1;
    private float elapsed;
    private bool leaving, finished;
    private bool routed;
    private RuruDialogueTools dialogueTools;
    private RuruStoryLibraryUI library;
    private bool readingFromLibrary;
    private float pauseUntil;
    private float motionStart;
    private Image motionActor;
    private StoryMotion motion;
    private Vector2 motionOrigin;
    private bool motionRunning;
    private bool InPause => story!=null && !finished && index<story.lines.Length && story.lines[index]!=null && story.lines[index].kind==StoryLineKind.Pause;
    private void OpenLibrary()
    {
        RuruSfx.StopErrorLine(this);
        readingFromLibrary=false;
        finished=true;
        dialogueTools.StopAuto();
        SetMusic(defaultMusic);
        if(soundSource!=null)soundSource.Stop();
        if(library==null) library=new RuruStoryLibraryUI(storyCanvas.transform,PlayEpisode,()=>{leaving=StoryFlow.Leave("SongSelectScene");});
        library.Show();
    }
    private void PlayEpisode(StoryEpisode episode)
    {
        if(episode==null||episode.story==null) return;
        // The library and the reading surface share an AudioSource, so
        // stop the library track before revealing a story.
        SetMusic(null,true);
        readingFromLibrary=true;
        library.Hide();
        Begin(episode.story);
    }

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
        PrepareStoryAudio();
        theme = Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        titleLabel.gameObject.SetActive(false);
        dialogueTools=new RuruDialogueTools((RectTransform)nextButton.transform.parent,Next,SkipStory);
        RuruDialogueLayout.AddShortcutHint(nextButton,nextLabel,"ENTER");
        nextButton.onClick.AddListener(Next);
        if(StoryFlow.LibraryMode){OpenLibrary();return;}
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
        RuruSfx.StopErrorLine(this);
        if(musicSource!=null)musicSource.Stop();
        if(soundSource!=null)soundSource.Stop();
        if (nextButton != null) nextButton.onClick.RemoveListener(Next);
        if(editorPreview!=null)Destroy(editorPreview);
    }

    private void Begin(StoryData data)
    {
        RuruSfx.StopErrorLine(this);
        story = data;
        dialogueTools.BeginHistorySection();
        dialogueTools.SetSkipAllowed(true);
        speakerLabel.gameObject.SetActive(true);
        nextButton.interactable=true;
        index = 0;
        leftExpression = rightExpression = 1;
        finished = false;
        SetMusic(ResolveEpisodeMusic(story!=null?story.music:null,defaultMusic,readingFromLibrary),readingFromLibrary);
        if (soundSource != null) soundSource.Stop();
        if (story == null || !story.HasLines)
        {
            titleLabel.text = "STORY";
            speakerLabel.text = "";
            RuruLocale.Render(bodyLabel,"스토리 데이터가 비어 있습니다.");
            bodyLabel.maxVisibleCharacters = int.MaxValue;
            RuruLocale.Bind(nextLabel,"돌아가기");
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
        RuruMenuFade.Reveal(nextButton.transform.parent,.65f,.28f,0f);
    }

    private void SkipNullLines()
    {
        while (index < story.lines.Length && story.lines[index] == null) index++;
    }

    private void ShowLine()
    {
        var line = story.lines[index];
        // Title and line numbers are authoring data, not visible story UI.
        bool narration=line.kind==StoryLineKind.Narration;
        bool pause=line.kind==StoryLineKind.Pause;
        speakerLabel.gameObject.SetActive(!narration&&!pause);
        speakerLabel.text = narration||pause ? "" : RuruLocale.Speaker(line.speaker);
        if(!pause) dialogueTools.Record(speakerLabel.text,RuruLocale.Translate(line.text));
        var bodyRect=bodyLabel.rectTransform;
        bodyRect.anchorMax=new Vector2(bodyRect.anchorMax.x,narration?.88f:.75f);
        bodyLabel.color=RuruConsoleUI.Ink;
        speakerLabel.color=RuruConsoleUI.Ink;
        RuruDialogueLayout.UpdateSpeakerNameplate(speakerLabel);
        bodyLabel.maxVisibleCharacters = int.MaxValue;
        RuruLocale.Render(bodyLabel,pause ? "" : line.text ?? "");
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
            leftExpression, line.hideLeft, !pino&&!narration&&!pause);
        SetPortrait(rightPortrait, line.rightPortrait, theme != null ? theme.pinoDialoguePortraits : null,
            rightExpression, line.hideRight, !lulu&&!narration&&!pause);
        RuruDialogueLayout.PlaceStoryPortraits(leftPortrait,rightPortrait,line);
        motionActor=lulu?leftPortrait:pino?rightPortrait:null;
        motion=line.motion;
        motionRunning=motionActor!=null&&motionActor.enabled&&motion!=StoryMotion.None;
        motionStart=Time.unscaledTime;
        if(motionActor!=null)motionOrigin=motionActor.rectTransform.anchoredPosition;
        if(motionRunning)ApplyStoryMotion(RuruMenuMotion.Effects?0f:1f);
        pauseUntil=Time.unscaledTime+Mathf.Max(0f,line.holdSeconds);
        nextButton.interactable=!pause;
        if(line.changeMusic)SetMusic(line.music,true);
        RuruDialogueLayout.ShowStoryBackdrop(background,RuruDialogueLayout.StoryBackground(line,story.background),true);
        bool more = false;
        for (int i = index + 1; i < story.lines.Length; i++)
            if (story.lines[i] != null) { more = true; break; }
        RuruLocale.Bind(nextLabel,more ? "다음" : "마무리");
        if (soundSource != null)
        {
            soundSource.Stop();
            if (line.sound != null) soundSource.PlayOneShot(line.sound);
        }
        RuruSfx.ErrorLine(line,this);
    }

    public static float StoryMotionSeconds(StoryMotion value)
    {
        switch(value)
        {
            case StoryMotion.Enter:return .46f;
            case StoryMotion.Exit:return .38f;
            case StoryMotion.Shake:return .34f;
            case StoryMotion.ShiftLeft:
            case StoryMotion.ShiftRight:return .40f;
            default:return .32f;
        }
    }

    private void ApplyStoryMotion(float progress)
    {
        if(motionActor==null)return;
        float t=Mathf.Clamp01(progress);
        float e=RuruMenuMotion.TravelProgress(t);
        float x=0f;
        switch(motion)
        {
            case StoryMotion.Enter:x=180f*(1f-RuruMenuMotion.LandingProgress(t,.025f));break;
            case StoryMotion.Exit:x=180f*e;break;
            case StoryMotion.Shake:x=Mathf.Sin(t*6f*Mathf.PI)*14f*(1f-t)*(1f-t);break;
            case StoryMotion.ShiftLeft:x=-36f*RuruMenuMotion.LandingProgress(t,.035f);break;
            case StoryMotion.ShiftRight:x=36f*RuruMenuMotion.LandingProgress(t,.035f);break;
        }
        motionActor.rectTransform.anchoredPosition=motionOrigin+Vector2.right*x;
        if(motion==StoryMotion.Enter||motion==StoryMotion.Exit)
        {
            var color=motionActor.color;
            color.a=motion==StoryMotion.Enter?1f-Mathf.Pow(1f-t,3f):1f-e;
            motionActor.color=color;
        }
        if(t>=1f)
        {
            motionRunning=false;
            if(motion==StoryMotion.Exit)motionActor.enabled=false;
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

    public static AudioClip ResolveStoryMusic(AudioClip authored,AudioClip fallback)
        =>authored!=null?authored:fallback;

    public static AudioClip ResolveEpisodeMusic(AudioClip authored,AudioClip fallback,bool fromLibrary)
        =>ResolveStoryMusic(authored,fromLibrary?null:fallback);

    public static float StoryMusicGain(float master,float music,float fade)
        =>RuruMusicMix.UserGain(master,music)*Mathf.Clamp01(fade);

    private void PrepareStoryAudio()
    {
        if(musicSource==null)musicSource=gameObject.AddComponent<AudioSource>();
        if(soundSource==null)soundSource=gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake=false;
        musicSource.loop=true;
        musicSource.spatialBlend=0f;
        musicSource.priority=32;
        soundSource.playOnAwake=false;
        soundSource.spatialBlend=0f;
        defaultMusic=Resources.Load<AudioClip>(DefaultMusicResource);
        if(defaultMusic==null)
            Debug.LogWarning("[Story] Default BGM not imported: Assets/Resources/스토리씬BGM.mp3");
        ApplyStoryVolumes();
    }

    private void SetMusic(AudioClip clip,bool restart=false)
    {
        if(musicSource==null)return;
        if(!restart&&musicSource.clip==clip&&musicSource.isPlaying)return;
        musicSource.Stop();
        musicSource.clip=clip;
        ApplyStoryVolumes();
        if(clip!=null)musicSource.Play();
    }

    private void ApplyStoryVolumes()
    {
        var save=SaveManager.Instance;
        float master=save!=null&&save.Data!=null?save.Data.masterVolume:1f;
        float music=save!=null&&save.Data!=null?save.Data.musicVolume:1f;
        float effects=save!=null&&save.Data!=null?save.Data.sfxVolume:1f;
        if(musicSource!=null)musicSource.volume=StoryMusicGain(master,music,musicFade)*RuruMusicMix.ClipGain(musicSource.clip);
        if(soundSource!=null)soundSource.volume=Mathf.Clamp01(master*effects);
    }

    private void Update()
    {
        bool audible=!leaving&&(!SceneLoadingTransition.IsLoading||SceneLoadingTransition.IsRevealing);
        musicFade=Mathf.MoveTowards(musicFade,audible?1f:0f,Time.unscaledDeltaTime/.22f);
        ApplyStoryVolumes();
        if (leaving) return;
        if(library!=null&&library.Visible){library.Tick();return;}
        if(motionRunning&&motionActor!=null)
            ApplyStoryMotion(RuruMenuMotion.Effects?(Time.unscaledTime-motionStart)/StoryMotionSeconds(motion):1f);
        if(InPause)
        {
            if(Time.unscaledTime>=pauseUntil&&!dialogueTools.Busy){nextButton.interactable=true;AdvanceCore();}
            return;
        }
        if(dialogueTools!=null){dialogueTools.HandleEscape(!finished || dialogueTools.Busy || RuruDialogueTools.SubmitPressed() || Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.A));dialogueTools.Tick(true,visible>=total,!finished);}
        if (story == null || finished || visible >= total || (dialogueTools!=null&&dialogueTools.Busy)) return;
        elapsed += Time.unscaledDeltaTime;
        float step = Mathf.Max(.001f, story.secondsPerCharacter);
        int count = Mathf.Min(total - visible, Mathf.FloorToInt(elapsed / step));
        if (count == 0) return;
        elapsed -= count * step;
        RuruSfx.TypeCharacters(bodyLabel,visible,visible+count);
        visible += count;
        bodyLabel.maxVisibleCharacters = visible;
    }

    public void Next()
    {
        if (leaving || InPause || (library!=null&&library.Visible) || SceneLoadingTransition.IsLoading || (dialogueTools!=null&&dialogueTools.Busy)) return;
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
            if(!InPause)RuruSfx.Play(RuruSfx.Cue.DialogueNext);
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
            RuruSfx.StopErrorLine(this);
            finished = true;
            if(readingFromLibrary){StoryFlow.MarkCompleted(story);OpenLibrary();return;}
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
        RuruSfx.StopErrorLine(this);
        dialogueTools.StopAuto();
        if(readingFromLibrary){OpenLibrary();return;}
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
