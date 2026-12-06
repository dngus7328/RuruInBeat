#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using LuluInBeat.MouseMode.ChartSystem;

// This entire class is absent from all Player builds, including Development Builds.
public sealed class RuruEditorQARunner : MonoBehaviour
{
    public const string ActiveKey="Ruru.QA.Active";
    public const string PendingKey="Ruru.QA.Pending";
    public const string StatusKey="Ruru.QA.Status";
    public const string SongRankPreviewKey="Ruru.QA.SongRankPreview";
    public const string StoryUnlockAllKey="Ruru.QA.StoryUnlockAll";
    public static bool StoryUnlockAll=>Application.isPlaying&&Active&&SessionState.GetBool(StoryUnlockAllKey,false);
    public static bool Active=>SessionState.GetBool(ActiveKey,false);
    public static string Status=>SessionState.GetString(StatusKey,"대기 중");
    public static bool Busy=>instance!=null&&instance.busy;
    private static RuruEditorQARunner instance;
    private bool busy;
    private Request lastResult;
    public static bool CanReplayResult
    {
        get
        {
            if(!Application.isPlaying||!Active||Busy||instance==null||instance.lastResult==null)
                return false;
            var result=FindObjectOfType<MouseModeResultFlow>(true);
            return result!=null&&result.EditorQAResultVisible&&!SceneLoadingTransition.IsLoading;
        }
    }
    private MouseModeChartAsset patternPreview;

    [Serializable]
    public sealed class Request
    {
        public string mode,chartPath,rank="B";
        public float seconds;
        public int chapter,sampleAchievement,songRankPreview,storyClears=-1;
        public bool autoJudge,invincible,newRecord,unlockAllStories;
        public string[] patterns;
        public float patternBpm=132f,patternSpacing;
    }

    // Editor-only isolated chart. Never modify selected.data or persist it.
    // One attack event per requested pattern, including repeated identical IDs.
    public static MouseModeChartData BuildPatternPreviewData(MouseModeChartData source,
        string[] patterns,float bpm,float spacingSeconds)
    {
        if(source==null||patterns==null||patterns.Length<1||patterns.Length>3)
            throw new ArgumentException("Choose one to three patterns.");
        bpm=Mathf.Clamp(bpm,60f,220f);
        float lead=0f;
        foreach(string id in patterns)
        {
            if(string.IsNullOrWhiteSpace(id))throw new ArgumentException("Empty pattern ID.");
            var spec=MouseModeBulletDirector.ParseAttack(id);
            if(spec.kind==MouseModeBulletDirector.AttackKind.Rain)
                lead=Mathf.Max(lead,8f+spec.warning);
            else if(spec.kind!=MouseModeBulletDirector.AttackKind.Legacy)
                lead=Mathf.Max(lead,spec.warning);
            else if(MouseModeBulletPatternLibrary.AlignDanger(id))
                lead=Mathf.Max(lead,MouseModeBulletPatternLibrary.FirstRiskCrossingBeat(id));
        }
        // Allow enemy entrance and pre-fire warning even for a lead-aligned attack.
        float firstBeat=Mathf.Ceil(lead)+Mathf.Max(4f,bpm/30f);
        float spacing=Mathf.Clamp(spacingSeconds,0f,8f)*bpm/60f;
        var data=new MouseModeChartData
        {
            songId=source.songId,level=source.level,difficulty=source.difficulty,
            bpm=bpm,beatZeroSeconds=0f,approachSeconds=source.approachSeconds
        };
        for(int i=0;i<patterns.Length;i++)
            data.attacks.Add(new MouseModeChartAttack{beat=firstBeat+i*spacing,patternId=patterns[i]});
        return data;
    }

    // UI-only sample, never passed to SaveManager.RecordClearedSong.
    // Stable catalog ordinal keeps the same rank after filtering/sorting.
    public static bool TrySampleSongRankScore(int mode,int ordinal,out int score)
    {
        score=0;
        switch(mode)
        {
            case 1:
                switch(Math.Max(0,ordinal)%6)
                {
                    case 0: score=1000000;break;
                    case 1: score=950000;break;
                    case 2: score=850000;break;
                    case 3: score=750000;break;
                    case 4: score=650000;break;
                }
                return true;
            case 2: return true;
            case 3: score=1000000;return true;
            case 4: score=925000;return true;
            case 5: score=850000;return true;
            case 6: score=750000;return true;
            case 7: score=650000;return true;
            case 8: score=975000;return true;
            default: return false;
        }
    }

    public static bool TrySongSelectPreviewScore(int ordinal,out int score)
    {
        score=0;
        return Application.isPlaying&&Active&&
            TrySampleSongRankScore(SessionState.GetInt(SongRankPreviewKey,0),ordinal,out score);
    }

    // Both the library and its song-select notification use the same isolated
    // preview data. All-unlocked mode keeps the actual viewed-state labels.
    public static SaveManager.SaveData BuildStorySampleData(StoryFlowSettings settings,int sample)
    {
        var fake=new SaveManager.SaveData{tutorialCompleted=true};
        if(settings!=null&&settings.episodes!=null)
            foreach(var e in settings.episodes)
                if(e!=null&&e.story!=null&&(e.prologue||e.requiredClears<sample))
                    fake.completedStoryIds.Add(e.story.Id);
        return fake;
    }

    public static void ApplyStoryPreview(StoryFlowSettings settings,ref SaveManager.SaveData data,ref int clears)
    {
        if(!Application.isPlaying||!Active||StoryUnlockAll)return;
        int sample=SessionState.GetInt("Ruru.QA.StoryClears",-1);
        if(sample<0)return;
        clears=sample;
        data=BuildStorySampleData(settings,sample);
    }

    public static void FocusGame()
    {
        var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if(type!=null)EditorWindow.GetWindow(type).Focus();
    }

    public static void Begin(Request request)
    {
        if(!Application.isPlaying||request==null)return;
        if(Busy||SceneLoadingTransition.IsLoading)
        {SetStatus("기존 화면 전환이 끝난 뒤 다시 실행하세요.");return;}
        SessionState.SetBool(ActiveKey,true);
        if(instance==null)
        {
            var go=new GameObject("RuruEditorQA");
            DontDestroyOnLoad(go);
            instance=go.AddComponent<RuruEditorQARunner>();
        }
        FocusGame();
        instance.StartCoroutine(instance.Run(request));
    }

    private static void SetStatus(string message)=>SessionState.SetString(StatusKey,message);

    private IEnumerator Run(Request r)
    {
        busy=true;
        SetStatus("실제 씬 불러오는 중: "+r.mode);
        try
        {
            string scene;
            switch(r.mode)
            {
                case "title":case "settings":scene="TitleScene";break;
                case "songs":scene="SongSelectScene";break;
                case "story":case "storyLibrary":scene="StoryScene";break;
                case "tutorial":case "practice":case "closing":scene="Tutorial";break;
                case "play":case "pause":case "result":case "patterns":scene="Mouse";break;
                default:SetStatus("지원하지 않는 화면");yield break;
            }
            if(!Application.CanStreamedLevelBeLoaded(scene))
            {SetStatus("Build Settings에 없는 씬: "+scene);yield break;}

            var selected=string.IsNullOrEmpty(r.chartPath)?null:
                AssetDatabase.LoadAssetAtPath<MouseModeChartAsset>(r.chartPath);
            if(scene=="Mouse"&&(selected==null||selected.data==null||selected.song==null))
            {SetStatus("유효한 곡을 선택하세요.");yield break;}

            lastResult=null;
            var previous=FindObjectOfType<PinoMouseCursorUI>(true);
            if(previous!=null)previous.ExitGameplay();
            Time.timeScale=1f;AudioListener.pause=false;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            int previewMode=scene=="SongSelectScene"?Mathf.Clamp(r.songRankPreview,0,8):0;
            // Set before any scene Awake; no dependency on a runner instance.
            SessionState.SetInt(SongRankPreviewKey,previewMode);
            bool storyPreview=r.mode=="storyLibrary"||r.mode=="songs";
            SessionState.SetBool(StoryUnlockAllKey,storyPreview&&r.unlockAllStories);
            SessionState.SetInt("Ruru.QA.StoryClears",r.mode=="storyLibrary"&&!r.unlockAllStories?r.storyClears:-1);
            if(r.mode=="storyLibrary")StoryFlow.PrepareLibraryPreview();
            else StoryFlow.PrepareDirectPreview();
            var previousPreview=patternPreview;
            if(r.mode=="patterns")
            {
                if(r.patterns==null||r.patterns.Length==0||r.patterns.Length>3)
                {SetStatus("탄막 패턴을 1~3개 선택하세요.");yield break;}
                var data=BuildPatternPreviewData(selected.data,r.patterns,r.patternBpm,r.patternSpacing);
                patternPreview=Instantiate(selected);
                patternPreview.hideFlags=HideFlags.DontSave;
                patternPreview.name="QA_PatternPreview";
                patternPreview.hideFromSongSelect=true;
                patternPreview.data=data;
            }
            else patternPreview=null;
            MouseModeSongSelection.Choose(scene=="Mouse"?(patternPreview!=null?patternPreview:selected):null);
            if(scene=="SongSelectScene"&&selected!=null)MouseModeSongSelection.RememberBrowse(selected);
            if(scene=="SongSelectScene"&&SceneManager.GetActiveScene().name==scene)
            {
                var currentMenu=FindObjectOfType<SongSelectMenuUI>();
                if(currentMenu!=null)
                {
                    if(previousPreview!=null)Destroy(previousPreview);
                    SetStatus(currentMenu.EditorQARefreshRankRecords());
                    yield break;
                }
            }
            yield return SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);
            if(previousPreview!=null)Destroy(previousPreview);
            yield return null;
            Canvas.ForceUpdateCanvases();

            if(r.mode=="songs")
            {
                var menu=FindObjectOfType<SongSelectMenuUI>();
                if(menu==null){SetStatus("선곡 UI 연결 누락");yield break;}
                SetStatus(menu.EditorQARefreshRankRecords());
                yield break;
            }
            if(r.mode=="settings")
            {
                // Use the actual settings controller after the authored intro.
                yield return new WaitForSecondsRealtime(2f);
                var menu=FindObjectOfType<TitleMenuController>(true);
                if(menu==null){SetStatus("설정 컨트롤러 없음");yield break;}
                menu.SetInputEnabled(true);
                menu.OpenSettings();
            }
            else if(r.mode=="closing")
            {
                var tutorial=FindObjectOfType<MouseTutorialController>(true);
                if(tutorial==null){SetStatus("튜토리얼 컨트롤러 없음");yield break;}
                tutorial.EditorQAClosing(true);
            }
            else if(r.mode=="result")
            {
                var result=FindObjectOfType<MouseModeResultFlow>(true);
                if(result==null){SetStatus("결과 컨트롤러 없음");yield break;}
                result.EditorQAPreview(r.rank,r.newRecord,r.sampleAchievement);
                if(!result.EditorQAResultVisible)
                {SetStatus("결과 UI 표시 실패");yield break;}
                lastResult=r;
                SetStatus(result.EditorQAResultStatus+" · 저장 차단");
                yield break;
            }
            else if(r.mode=="play"||r.mode=="pause"||r.mode=="practice"||r.mode=="patterns")
            {
                float offset=r.seconds;
                if(r.mode=="practice")
                {
                    var tutorial=FindObjectOfType<MouseTutorialController>(true);
                    if(tutorial==null){SetStatus("튜토리얼 컨트롤러 없음");yield break;}
                    tutorial.EditorQAEnterPractice();
                    // Chapter zero is a silent interactive prelude, not song
                    // position zero. Keep the chart disabled until real completion.
                    if(r.chapter==0)
                    {
                        SetStatus("이동 실습 · 원형 피노 대사창 · 음악 시작 대기 · 저장 차단");
                        yield break;
                    }
                    offset=tutorial.EditorQAChapterSeconds(r.chapter);
                }
                var boot=FindObjectOfType<MouseBootSequenceUI>(true);
                var chart=FindObjectOfType<MouseModeChartPlayer>(true);
                var pino=FindObjectOfType<PinoMouseCursorUI>(true);
                var bullets=FindObjectOfType<MouseModeBulletDirector>(true);
                if(boot==null||chart==null||pino==null)
                {SetStatus("플레이 시스템 연결 누락");yield break;}
                if(bullets!=null)bullets.EditorQAInvincible=r.invincible;
                if(r.mode=="patterns")
                {
                    if(bullets==null){SetStatus("탄막 컨트롤러 없음");yield break;}
                    offset=0f;
                    var audio=chart.GetComponent<AudioSource>();
                    if(audio!=null)audio.mute=true;
                }
                boot.EditorQAOpenGameplay();
                yield return null;
                chart.EditorQASeek(offset,r.mode=="patterns"?false:r.autoJudge);
                pino.EnterGameplay();
                if(r.mode=="pause")
                {
                    yield return null;
                    pino.PauseGame();
                    if(!pino.IsPaused){SetStatus("일시정지 진입 실패: Game 뷰 포커스 확인");yield break;}
                }
            }
            SetStatus(r.mode=="patterns"?"탄막 검수 · "+r.patterns.Length+"개 패턴 · "+
                r.patternBpm.ToString("0.#")+" BPM · 기록 차단":
                "검수 중 · "+scene+" / "+r.mode+" · 저장 차단");
        }
        finally{busy=false;}
    }

    public static void ReplayResult()
    {
        if(!CanReplayResult)return;
        var result=FindObjectOfType<MouseModeResultFlow>(true);
        if(result==null)return;
        FocusGame();
        result.EditorQAPreview(instance.lastResult.rank,instance.lastResult.newRecord,instance.lastResult.sampleAchievement);
        SetStatus(result.EditorQAResultStatus+" · 연출 다시 재생 · 저장 차단");
    }

    public static void HitEffect(MouseModeNoteKind kind,string grade)
    {
        if(!Active||Busy)return;
        var chart=FindObjectOfType<MouseModeChartPlayer>(true);
        if(chart==null||!chart.IsChartPlaying){SetStatus("먼저 인게임으로 진입하세요.");return;}
        FocusGame();
        chart.EditorQAHitEffect(kind,grade);
        SetStatus(grade+" / "+kind+" 연출 · 기록 미반영");
    }

    public static void Capture()
    {
        if(!Active||Busy||instance==null)return;
        FocusGame();
        instance.StartCoroutine(instance.CaptureFrame());
    }

    private IEnumerator CaptureFrame()
    {
        yield return new WaitForEndOfFrame();
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/RuruQA"));
        Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,SceneManager.GetActiveScene().name+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".png");
        var image=ScreenCapture.CaptureScreenshotAsTexture();
        if(image==null){SetStatus("캡처 실패: Game 뷰를 확인하세요.");yield break;}
        File.WriteAllBytes(path,image.EncodeToPNG());
        Destroy(image);
        SetStatus("캡처: "+Path.GetFileName(path));
        EditorUtility.RevealInFinder(path);
    }

    private void OnDestroy()
    {
        if(instance==this)instance=null;
        if(patternPreview!=null)
        {
            if(MouseModeSongSelection.CurrentChart==patternPreview)MouseModeSongSelection.Choose(null);
            Destroy(patternPreview);
        }
    }
}
#endif
