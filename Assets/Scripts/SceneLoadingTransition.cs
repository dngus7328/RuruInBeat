using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Context-specific opaque transition mattes. Gameplay destinations
/// hand off to the existing power-on overlay without a second opening.</summary>
[DisallowMultipleComponent]
public sealed class SceneLoadingTransition : MonoBehaviour
{
    private static SceneLoadingTransition current;
    private static string pendingRetryScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRetryMarker(){pendingRetryScene=null;}

    // The receiving boot sequence consumes this once. No global last-song
    // heuristic: returning from song selection always gets the full intro.
    public static bool ConsumeGameplayRetry(string sceneName)
    {
        bool retry=!string.IsNullOrEmpty(pendingRetryScene)&&pendingRetryScene==sceneName;
        pendingRetryScene=null;
        return retry;
    }
    private Canvas loadingCanvas;
    private CanvasGroup overlayGroup;
    private RectTransform cover;
    private CanvasGroup coverGroup;
    private Image coverFill;
    private RuruTransitionMatte singlePlate;
    private bool revealing;
    private bool effectsEnabled;
    private CanvasGroup loadingTextGroup;
    private TMP_Text loadingLabel;
    private TMP_Text songTitle;
    private Coroutine running;

    private const float GameplayHandoffSeconds = .20f;
    private const float LoadingTextDelaySeconds = .12f;
    private const float LoadingTextFadeSeconds = .10f;

    public static bool IsLoading => current != null && current.running != null;
    public static bool IsRevealing => IsLoading && current.revealing;
    public static bool IsCovering => IsLoading && !current.revealing &&
        current.coverGroup != null && current.coverGroup.alpha < .999f;

    public static bool Load(string sceneName)
    {
        if (IsLoading) return false;
        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("[SceneLoading] Scene is not available in Build Settings: " + sceneName);
            return false;
        }
        EnsureInstance();
        pendingRetryScene=null;
        current.running = current.StartCoroutine(current.ChangeScene(sceneName));
        return true;
    }

    public static Vector2 NormalizeOrigin(Vector2 screenPoint,Vector2 viewport)
    {
        if(viewport.x<=0f||viewport.y<=0f)return new Vector2(.5f,.5f);
        return new Vector2(Mathf.Clamp01(screenPoint.x/viewport.x),
            Mathf.Clamp01(screenPoint.y/viewport.y));
    }

    private static void EnsureInstance()
    {
        if (current != null) return;
        GameObject root = new GameObject("SceneLoadingTransition",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        current = root.AddComponent<SceneLoadingTransition>();
    }

#if UNITY_EDITOR
    public static Canvas PrepareLayoutForEditor()
    {
        if (!Application.isPlaying) return null;
        EnsureInstance();
        return current.loadingCanvas;
    }
#endif

    private void Awake()
    {
        if (current != null && current != this)
        {
            Destroy(gameObject);
            return;
        }
        current = this;
        DontDestroyOnLoad(gameObject);
        BuildOverlay();
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    private void BuildOverlay()
    {
        loadingCanvas = GetComponent<Canvas>();
        loadingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        loadingCanvas.sortingOrder = 30000;
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;

        overlayGroup = GetComponent<CanvasGroup>();
        overlayGroup.alpha = 1f;
        overlayGroup.interactable = false;
        overlayGroup.blocksRaycasts = true;

        // The mask moves; the invisible input barrier stays over the whole
        // viewport until the transition finishes, even in the uncovered area.
        var barrier = RuruConsoleUI.Strip(transform,"TransitionInputBarrier",0f,0f,1f,1f,Color.clear);
        barrier.raycastTarget = true;
        var plate = AddRect("SingleWipePlate", transform, new Vector2(.5f,.5f), new Vector2(.5f,.5f));
        singlePlate=plate.gameObject.AddComponent<RuruTransitionMatte>();
        singlePlate.ConfigureSinglePlate();
        singlePlate.raycastTarget=false;
        singlePlate.enabled=false;
        cover = AddRect("MatteBackground", transform, Vector2.zero, Vector2.one);
        coverGroup=cover.gameObject.AddComponent<CanvasGroup>();
        coverGroup.interactable=false;
        coverGroup.blocksRaycasts=false;
        coverFill=cover.gameObject.AddComponent<Image>();
        coverFill.color=RuruConsoleUI.Ink;
        coverFill.raycastTarget=false;

        // An editorial text-only loading layout; no panel, progress graphic,
        // fake percentage, jacket or metadata beyond the actual selected song.
        var stage = RuruConsoleUI.Stage(cover,"LoadingConsoleStage");
        loadingTextGroup = stage.gameObject.AddComponent<CanvasGroup>();
        loadingTextGroup.interactable = false;
        loadingTextGroup.blocksRaycasts = false;
        loadingLabel = RuruConsoleUI.Text(stage,"LoadingTitle","LOADING",.28f,.425f,.72f,.575f,
            60f,RuruConsoleUI.Paper,TextAlignmentOptions.Center);
        loadingLabel.characterSpacing = 6f;
        songTitle = RuruConsoleUI.Text(stage,"LoadingSongTitle","",.034f,.046f,.67f,.101f,
            30f,RuruConsoleUI.Paper,TextAlignmentOptions.MidlineLeft);
        loadingTextGroup.alpha = 0f;

        foreach (var rt in GetComponentsInChildren<RectTransform>(true))
            RuruEditableUILayout.Apply(rt);
        // The full-screen matte must not inherit obsolete wipe offsets.
        cover.anchorMin = Vector2.zero;
        cover.anchorMax = Vector2.one;
        cover.offsetMin = cover.offsetMax = Vector2.zero;
        cover.localScale = Vector3.one;
        cover.localRotation = Quaternion.identity;
        plate.anchorMin=plate.anchorMax=plate.pivot=new Vector2(.5f,.5f);
        plate.localScale=Vector3.one;
        plate.localRotation=Quaternion.identity;
        loadingCanvas.enabled = false;
    }

    private static RectTransform AddRect(string name,Transform parent,Vector2 min,Vector2 max)
    {
        var obj = new GameObject(name,typeof(RectTransform));
        var rt = obj.GetComponent<RectTransform>();
        rt.SetParent(parent,false);
        rt.anchorMin=min; rt.anchorMax=max;
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        return rt;
    }

    public static float LayerProgress(float progress,float delay)
    {
        float d=Mathf.Clamp(delay,0f,.25f);
        return Mathf.SmoothStep(0f,1f,Mathf.Clamp01((progress-d)/(1f-d)));
    }

    public static float LayerDelay(Vector2 center,Vector2 focus)
    {
        return .20f*Mathf.Clamp01(Vector2.Distance(center,focus)/1.414214f);
    }

    public static float CoverOpacity(float progress,bool opening,bool effects)
    {
        float t=Mathf.Clamp01(progress);
        // Let the actual selected interface move first. On opening, release
        // the cover immediately, not after another isolated wipe animation.
        if(!opening&&effects)t=Mathf.Clamp01((t-.10f)/.90f);
        float v=Mathf.SmoothStep(0f,1f,t);
        return opening?1f-v:v;
    }

    public static bool IsGameplayDestination(string sceneName)
    {
        return sceneName == "Mouse" || sceneName == "Tutorial" ||
            (sceneName != null && sceneName.StartsWith("Mouse_",System.StringComparison.Ordinal));
    }

    public static int WipeDirection(string from,string to)
    {
        // Returning to the selection or title reverses the visual direction.
        return to == "TitleScene" || (to == "SongSelectScene" && from != "TitleScene") ? -1 : 1;
    }

    public static int TransitionProfile(string from,string to)
    {
        if (IsGameplayDestination(to))
            return from == to ? RuruTransitionMatte.Retry : RuruTransitionMatte.EnterPlay;
        if (from == "StoryScene" || to == "StoryScene") return RuruTransitionMatte.Story;
        if (from == "TitleScene" || to == "TitleScene") return RuruTransitionMatte.Record;
        return RuruTransitionMatte.ReturnSongs;
    }

    public static float TransitionSeconds(int profile,bool opening)
    {
        switch(profile)
        {
            // Intentional navigation rhythm: spend the time on visible
            // motion, not an artificial loading hold. Retries stay shorter
            // because gameplay already has its own power-on/countdown.
            case RuruTransitionMatte.Record: return opening?.92f:.78f;
            case RuruTransitionMatte.Story: return opening?.85f:.70f;
            case RuruTransitionMatte.Retry: return opening?.36f:.36f;
            case RuruTransitionMatte.EnterPlay: return opening?.48f:.48f;
            default: return opening?.85f:.70f;
        }
    }

    public static float MatteCoverage(float progress,bool opening)
    {
        float t=Mathf.Clamp01(progress);
        float eased=t*t*(3f-2f*t);
        return opening?1f-eased:eased;
    }

    // The full reference plate is 2950 x 1080. Cover-fit relative to the
    // 1920 x 1080 safe area keeps both slanted edges outside every viewport
    // at the opaque handoff, including ultrawide and portrait windows.
    public static Vector2 SinglePlateSize(Vector2 viewport)
    {
        float height=Mathf.Max(1f,Mathf.Max(viewport.y,viewport.x*1080f/1920f));
        return new Vector2(height*2950f/1080f,height);
    }

    public static float SinglePlatePosition(Vector2 viewport,float progress,bool opening,int direction)
    {
        float extent=(Mathf.Max(0f,viewport.x)+SinglePlateSize(viewport).x)*.5f+2f;
        float t=RuruMenuMotion.TravelProgress(progress);
        float sign=direction<0?-1f:1f;
        return sign*extent*(opening?-t:1f-t);
    }

    private void SetCover(float progress,bool opening,int direction,int profile)
    {
        float t=Mathf.Clamp01(progress);
        bool opaque=opening?t<=0f:t>=1f;
        bool transparent=opening?t>=1f:t<=0f;
        coverFill.color=effectsEnabled?(Color)RuruTransitionMatte.SinglePlateInk:(Color)RuruConsoleUI.Ink;
        // Endpoints do not depend on a texture or on whether a frame was
        // skipped. The solid hold remains visible throughout real loading.
        coverGroup.alpha=effectsEnabled?(opaque?1f:0f):CoverOpacity(t,opening,false);
        bool moving=effectsEnabled&&!opaque&&!transparent;
        singlePlate.enabled=moving;
        if(!moving)return;
        Vector2 viewport=cover.rect.size;
        var rt=singlePlate.rectTransform;
        Vector2 size=SinglePlateSize(viewport);
        if(rt.sizeDelta!=size)rt.sizeDelta=size;
        rt.anchoredPosition=new Vector2(SinglePlatePosition(viewport,t,opening,direction),0f);
    }

    private void UpdateLoadingText(float elapsed)
    {
        float t=Mathf.Clamp01((elapsed-LoadingTextDelaySeconds)/LoadingTextFadeSeconds);
        loadingTextGroup.alpha=Mathf.SmoothStep(0f,1f,t);
        if(loadingLabel!=null)loadingLabel.characterSpacing=Mathf.Lerp(10f,6f,t);
    }

    private void SetLoadingTitle(string destination)
    {
        var chart = MouseModeSongSelection.CurrentChart;
        bool show = destination != "Tutorial" && IsGameplayDestination(destination) && chart != null;
        string value = show ? MouseModeSongSelection.DisplayTitle(chart) : "";
        RuruConsoleUI.EnsureGlyphs(songTitle.font,value);
        songTitle.text = value;
        songTitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
    }

    private IEnumerator Wipe(bool opening,int direction,int profile)
    {
        // Slow only the authored wipe. Reduced effects retains its original
        // quick fade; actual loading and gameplay handoff are unchanged.
        float seconds=effectsEnabled?TransitionSeconds(profile,opening):.12f;
        float elapsed=0f;
        float initialTextAlpha=loadingTextGroup.alpha;
        SetCover(0f,opening,direction,profile);
        while(elapsed<seconds)
        {
            yield return null;
            elapsed+=Time.unscaledDeltaTime;
            float t=Mathf.Clamp01(elapsed/seconds);
            SetCover(t,opening,direction,profile);
            if(opening)loadingTextGroup.alpha=initialTextAlpha*(1f-Mathf.Clamp01(t*3f));
        }
        SetCover(1f,opening,direction,profile);
        // Render one fully opaque frame before any scene activation.
        if(!opening)yield return null;
    }

    private IEnumerator ChangeScene(string sceneName)
    {
        string from=SceneManager.GetActiveScene().name;
        int direction=WipeDirection(from,sceneName);
        int profile=TransitionProfile(from,sceneName);
        bool gameplay=IsGameplayDestination(sceneName);
        var save=SaveManager.Instance;
        effectsEnabled=save==null||save.Data==null||save.Data.effectDisplay;
        revealing=false;
        overlayGroup.alpha=1f;
        loadingTextGroup.alpha=0f;
        SetLoadingTitle(sceneName);
        SetCover(0f,false,direction,profile);
        loadingCanvas.enabled=true;
        yield return Wipe(false,direction,profile);
        // Activate only after a full opaque frame; actual loading time is
        // never padded with an artificial loading hold.
        AsyncOperation operation=null;
        try { operation=SceneManager.LoadSceneAsync(sceneName); }
        catch(System.Exception ex) { Debug.LogException(ex); }
        if(operation==null)
        {
            Debug.LogError("[SceneLoading] Could not begin loading: "+sceneName);
            revealing=true;
            yield return Wipe(true,direction,profile);
            revealing=false;
            singlePlate.enabled=false;
            loadingTextGroup.alpha=0f;
            loadingCanvas.enabled=false;
            running=null;
            yield break;
        }
        pendingRetryScene=gameplay&&profile==RuruTransitionMatte.Retry?sceneName:null;
        operation.allowSceneActivation=false;

        float waitStart=Time.realtimeSinceStartup;
        while(operation.progress<.9f)
        {
            float elapsed=Time.realtimeSinceStartup-waitStart;
            UpdateLoadingText(elapsed);
            yield return null;
        }
        // No artificial minimum hold or fake 100% screen.
        operation.allowSceneActivation=true;
        while(!operation.isDone)
        {
            float elapsed=Time.realtimeSinceStartup-waitStart;
            UpdateLoadingText(elapsed);
            yield return null;
        }

        Time.timeScale=1f;
        AudioListener.pause=false;
        yield return null;

        if(gameplay)
        {
            // The existing MouseBootSequence waits for IsLoading to clear.
            // Fade onto its already-closed black screen, not a second wipe
            // that reveals the board before the power-on sequence.
            float elapsed=0f;
            while(elapsed<GameplayHandoffSeconds)
            {
                elapsed+=Time.unscaledDeltaTime;
                float t=Mathf.Clamp01(elapsed/GameplayHandoffSeconds);
                overlayGroup.alpha=1f-t;
                yield return null;
            }
            overlayGroup.alpha=0f;
        }
        else
        {
            revealing=true;
            yield return Wipe(true,direction,profile);
        }

        singlePlate.enabled=false;
        revealing=false;
        loadingCanvas.enabled=false;
        loadingTextGroup.alpha=0f;
        running=null;
    }
}
