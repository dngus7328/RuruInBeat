using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Context-specific opaque transition mattes. Gameplay destinations
/// hand off to the existing power-on overlay without a second opening.</summary>
[DisallowMultipleComponent]
public sealed class SceneLoadingTransition : MonoBehaviour
{
    private static SceneLoadingTransition current;
    private Canvas loadingCanvas;
    private CanvasGroup overlayGroup;
    private RectTransform cover;
    private RuruTransitionMatte matte;
    private CanvasGroup loadingTextGroup;
    private TMP_Text loadingLabel;
    private TMP_Text songTitle;
    private Coroutine running;
    private Vector2 transitionOrigin = new Vector2(.5f,.5f);

    private const float GameplayHandoffSeconds = .20f;
    private const float LoadingTextDelaySeconds = .12f;
    private const float LoadingTextFadeSeconds = .10f;

    public static bool IsLoading => current != null && current.running != null;

    public static bool Load(string sceneName)
    {
        if (IsLoading) return false;
        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("[SceneLoading] Scene is not available in Build Settings: " + sceneName);
            return false;
        }
        // Capture before building the overlay or replacing the EventSystem.
        Vector2 origin = CaptureTransitionOrigin();
        EnsureInstance();
        current.transitionOrigin = origin;
        current.running = current.StartCoroutine(current.ChangeScene(sceneName));
        return true;
    }

    public static Vector2 NormalizeOrigin(Vector2 screenPoint,Vector2 viewport)
    {
        if(viewport.x<=0f||viewport.y<=0f)return new Vector2(.5f,.5f);
        return new Vector2(Mathf.Clamp01(screenPoint.x/viewport.x),
            Mathf.Clamp01(screenPoint.y/viewport.y));
    }

    private static Vector2 CaptureTransitionOrigin()
    {
        Vector2 viewport=new Vector2(Screen.width,Screen.height);
        if(Cursor.lockState!=CursorLockMode.Locked &&
            (Input.GetMouseButtonDown(0)||Input.GetMouseButtonUp(0)))
            return NormalizeOrigin(Input.mousePosition,viewport);
        // Keyboard submit or programmatic navigation: use selected UI focus,
        // never a stale pointer position left somewhere unrelated.
        var selected=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
        var rt=selected!=null?selected.transform as RectTransform:null;
        if(rt!=null&&rt.gameObject.activeInHierarchy)
        {
            Canvas canvas=rt.GetComponentInParent<Canvas>();
            if(canvas!=null)
            {
                Canvas root=canvas.rootCanvas;
                Camera cam=root.renderMode==RenderMode.ScreenSpaceOverlay?null:root.worldCamera;
                if(root.renderMode!=RenderMode.ScreenSpaceOverlay&&cam==null)cam=Camera.main;
                Vector2 point=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(rt.rect.center));
                return NormalizeOrigin(point,viewport);
            }
        }
        return new Vector2(.5f,.5f);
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
        cover = AddRect("MatteBackground", transform, Vector2.zero, Vector2.one);
        matte = cover.gameObject.AddComponent<RuruTransitionMatte>();
        matte.color = RuruConsoleUI.Ink;
        matte.raycastTarget = false;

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
            case RuruTransitionMatte.Record: return opening?.24f:.22f;
            case RuruTransitionMatte.Story: return opening?.23f:.19f;
            case RuruTransitionMatte.Retry: return opening?.13f:.10f;
            case RuruTransitionMatte.EnterPlay: return opening?.18f:.16f;
            default: return opening?.18f:.15f;
        }
    }

    public static float MatteCoverage(float progress,bool opening)
    {
        float t=Mathf.Clamp01(progress);
        float eased=t*t*(3f-2f*t);
        return opening?1f-eased:eased;
    }

    private void SetMatte(int profile,float coverage,int direction,bool opening)
    {
        var save=SaveManager.Instance;
        bool effects=save==null || save.Data==null || save.Data.effectDisplay;
        matte.SetState(profile,coverage,direction,opening,effects,transitionOrigin);
    }

    private void UpdateLoadingText(float elapsed)
    {
        float t=Mathf.Clamp01((elapsed-LoadingTextDelaySeconds)/LoadingTextFadeSeconds);
        loadingTextGroup.alpha=Mathf.SmoothStep(0f,1f,t);
        // Only real waits reveal the text. No fake percentage or extra hold.
        if(loadingLabel!=null) loadingLabel.characterSpacing=Mathf.Lerp(10f,6f,t);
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

    private IEnumerator Wipe(bool revealing,int direction,int profile)
    {
        float seconds=TransitionSeconds(profile,revealing);
        float elapsed=0f;
        float initialTextAlpha=loadingTextGroup.alpha;
        SetMatte(profile,MatteCoverage(0f,revealing),direction,revealing);
        while(elapsed<seconds)
        {
            elapsed+=Time.unscaledDeltaTime;
            float t=Mathf.Clamp01(elapsed/seconds);
            SetMatte(profile,MatteCoverage(t,revealing),direction,revealing);
            if(revealing)loadingTextGroup.alpha=initialTextAlpha*(1f-Mathf.Clamp01(t*3f));
            yield return null;
        }
        SetMatte(profile,MatteCoverage(1f,revealing),direction,revealing);
    }

    private IEnumerator ChangeScene(string sceneName)
    {
        string from=SceneManager.GetActiveScene().name;
        int direction=WipeDirection(from,sceneName);
        int profile=TransitionProfile(from,sceneName);
        bool gameplay=IsGameplayDestination(sceneName);
        overlayGroup.alpha=1f;
        loadingTextGroup.alpha=0f;
        SetLoadingTitle(sceneName);
        SetMatte(profile,0f,direction,false);
        loadingCanvas.enabled=true;
        yield return Wipe(false,direction,profile);
        // The new scene is never activated before the viewport is opaque.
        // At this exact endpoint the mesh is a full, unbroken rectangle.
        AsyncOperation operation=SceneManager.LoadSceneAsync(sceneName);
        if(operation==null)
        {
            Debug.LogError("[SceneLoading] Could not begin loading: "+sceneName);
            yield return Wipe(true,direction,profile);
            loadingCanvas.enabled=false;
            running=null;
            yield break;
        }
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
            yield return Wipe(true,direction,profile);

        loadingCanvas.enabled=false;
        loadingTextGroup.alpha=0f;
        running=null;
    }
}
