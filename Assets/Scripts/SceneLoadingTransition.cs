using System.Collections;
using System.Collections.Generic;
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
    private CanvasGroup coverGroup;
    private CanvasGroup printGroup;
    private RawImage mainPrint;
    private RawImage accentPrint;
    private bool revealing;
    private bool effectsEnabled;
    private float heldPrintAlpha;
    private sealed class VisualLayer
    {
        public RectTransform rect;
        public CanvasGroup group;
        public Vector2 position, offset;
        public float alpha, delay;
    }
    private readonly List<VisualLayer> visualLayers = new List<VisualLayer>();
    private CanvasGroup loadingTextGroup;
    private TMP_Text loadingLabel;
    private TMP_Text songTitle;
    private Coroutine running;
    private Vector2 transitionOrigin = new Vector2(.5f,.5f);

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
        coverGroup=cover.gameObject.AddComponent<CanvasGroup>();
        coverGroup.interactable=false;
        coverGroup.blocksRaycasts=false;
        var fill=cover.gameObject.AddComponent<Image>();
        fill.color=RuruConsoleUI.Ink;
        fill.raycastTarget=false;
        var printRoot=AddRect("TransitionPrint",cover,Vector2.zero,Vector2.one);
        printGroup=printRoot.gameObject.AddComponent<CanvasGroup>();
        printGroup.interactable=false;
        printGroup.blocksRaycasts=false;
        mainPrint=AddPrint(printRoot,"TransitionPrint_Main");
        accentPrint=AddPrint(printRoot,"TransitionPrint_Accent");
        printGroup.alpha=0f;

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

    private static RawImage AddPrint(RectTransform parent,string name)
    {
        var rt=AddRect(name,parent,new Vector2(.5f,.5f),new Vector2(.5f,.5f));
        var image=rt.gameObject.AddComponent<RawImage>();
        image.texture=Resources.Load<Texture2D>("RuruArt/UI/"+name);
        image.enabled=image.texture!=null;
        image.raycastTarget=false;
        return image;
    }

    private void SetPrint(float alpha,float travel,int direction)
    {
        printGroup.alpha=effectsEnabled?Mathf.Clamp01(alpha):0f;
        if(printGroup.alpha<=0f)return;
        // Cover-fit at every aspect ratio. Independent print layers move
        // at different rates; the backing fill always covers the viewport.
        Vector2 size=cover.rect.size;
        float height=Mathf.Max(size.y,size.x*9f/16f);
        Vector2 full=new Vector2(height*16f/9f,height)*1.10f;
        if(mainPrint!=null)
        {
            mainPrint.rectTransform.sizeDelta=full;
            mainPrint.rectTransform.anchoredPosition=new Vector2(travel*52f*direction,0f);
        }
        if(accentPrint!=null)
        {
            accentPrint.rectTransform.sizeDelta=full;
            accentPrint.rectTransform.anchoredPosition=new Vector2(travel*84f*direction,0f);
        }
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

    private void CaptureVisuals(string sceneName,int direction,bool incoming)
    {
        RestoreVisuals();
        if(!effectsEnabled)return;
        if(sceneName=="TitleScene"&&incoming)return; // own authored title intro
        string rootName;
        string[] names;
        if(sceneName=="TitleScene")
        {
            rootName="Canvas";
            names=new[]{"Logo","MenuRoot/StartButton","MenuRoot/SettingsButton","MenuRoot/ExitButton"};
        }
        else if(sceneName=="SongSelectScene")
        {
            rootName="SongSelectCanvas";
            names=new[]{"PageHeading","PageSubtitle","TrackCount","TrackListPanel",
                "SelectedTrackPanel","BackToTitle","StoryLibraryButton","Footnote",
                "TopRule","BottomRule"};
        }
        else return; // gameplay and story retain their own authored motion
        Transform root=null;
        foreach(var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if(go.name==rootName){root=go.transform;break;}
        if(root==null)return;
        var canvas=root.GetComponent<Canvas>();
        Camera cam=canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?
            canvas.worldCamera:null;
        Vector2 viewport=new Vector2(Screen.width,Screen.height);
        foreach(string name in names)
        {
            var rt=root.Find(name) as RectTransform;
            if(rt==null||!rt.gameObject.activeInHierarchy)continue;
            var group=rt.GetComponent<CanvasGroup>();
            if(group==null)group=rt.gameObject.AddComponent<CanvasGroup>();
            Vector2 point=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(rt.rect.center));
            Vector2 uv=NormalizeOrigin(point,viewport);
            float delay=incoming?LayerDelay(uv,new Vector2(1f-transitionOrigin.x,transitionOrigin.y)):
                LayerDelay(uv,transitionOrigin);
            float distance=18f+28f*delay/.20f;
            // Tiny, deliberate movement of actual authored UI, not a
            // substitute layout or a second full-screen slide.
            var offset=new Vector2((incoming?1f:-1f)*direction*distance,
                (uv.y-.5f)*(incoming?12f:-12f));
            visualLayers.Add(new VisualLayer{rect=rt,group=group,position=rt.anchoredPosition,
                alpha=group.alpha,offset=offset,delay=delay});
        }
    }

    private void ApplyVisuals(float progress,bool incoming)
    {
        foreach(var layer in visualLayers)
        {
            if(layer.rect==null||layer.group==null)continue;
            float motion=LayerProgress(progress,layer.delay);
            float amount=incoming?1f-motion:motion;
            layer.rect.anchoredPosition=layer.position+layer.offset*amount;
            layer.group.alpha=layer.alpha*(1f-amount);
        }
    }

    private void RestoreVisuals()
    {
        foreach(var layer in visualLayers)
        {
            if(layer.rect!=null)layer.rect.anchoredPosition=layer.position;
            if(layer.group!=null)layer.group.alpha=layer.alpha;
        }
        visualLayers.Clear();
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
            case RuruTransitionMatte.Record: return opening?.30f:.24f;
            case RuruTransitionMatte.Story: return opening?.23f:.19f;
            case RuruTransitionMatte.Retry: return opening?.12f:.10f;
            case RuruTransitionMatte.EnterPlay: return opening?.18f:.18f;
            default: return opening?.26f:.18f;
        }
    }

    public static float MatteCoverage(float progress,bool opening)
    {
        float t=Mathf.Clamp01(progress);
        float eased=t*t*(3f-2f*t);
        return opening?1f-eased:eased;
    }

    private void SetCover(float progress,bool opening,int direction,int profile)
    {
        float t=Mathf.Clamp01(progress);
        coverGroup.alpha=CoverOpacity(t,opening,effectsEnabled);
        // Retry and gameplay use a restrained exit to the original boot
        // animation; the two print graphics never become a second shutter.
        float strength=profile==RuruTransitionMatte.Retry?.30f:
            profile==RuruTransitionMatte.EnterPlay?.58f:1f;
        float travel=opening?-t:1f-t;
        float alpha=opening?heldPrintAlpha:strength*Mathf.SmoothStep(0f,1f,t);
        SetPrint(alpha,travel,direction);
    }

    private void UpdateLoadingText(float elapsed)
    {
        float t=Mathf.Clamp01((elapsed-LoadingTextDelaySeconds)/LoadingTextFadeSeconds);
        loadingTextGroup.alpha=Mathf.SmoothStep(0f,1f,t);
        // The graphic is a transition, not extra loading-screen content.
        SetPrint(heldPrintAlpha*(1f-loadingTextGroup.alpha),0f,1);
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

    private IEnumerator Wipe(bool opening,int direction,int profile)
    {
        float seconds=effectsEnabled?TransitionSeconds(profile,opening):.12f;
        float elapsed=0f;
        float initialTextAlpha=loadingTextGroup.alpha;
        ApplyVisuals(0f,opening);
        SetCover(0f,opening,direction,profile);
        while(elapsed<seconds)
        {
            yield return null;
            elapsed+=Time.unscaledDeltaTime;
            float t=Mathf.Clamp01(elapsed/seconds);
            ApplyVisuals(t,opening);
            SetCover(t,opening,direction,profile);
            if(opening)loadingTextGroup.alpha=initialTextAlpha*(1f-Mathf.Clamp01(t*3f));
        }
        ApplyVisuals(1f,opening);
        SetCover(1f,opening,direction,profile);
        if(opening)RestoreVisuals();
        // Guarantee that the fully opaque endpoint was rendered before any
        // scene activation; keep input blocked until the reveal finishes.
        else yield return null;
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
        CaptureVisuals(from,direction,false);
        SetCover(0f,false,direction,profile);
        loadingCanvas.enabled=true;
        yield return Wipe(false,direction,profile);
        heldPrintAlpha=printGroup.alpha;
        // Restore the authored UI underneath the completely opaque cover.
        RestoreVisuals();
        // Activate only after a full opaque frame; actual loading time is
        // never padded with an artificial loading hold.
        AsyncOperation operation=SceneManager.LoadSceneAsync(sceneName);
        if(operation==null)
        {
            Debug.LogError("[SceneLoading] Could not begin loading: "+sceneName);
            revealing=true;
            yield return Wipe(true,direction,profile);
            revealing=false;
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
        {
            heldPrintAlpha=printGroup.alpha;
            CaptureVisuals(sceneName,direction,true);
            revealing=true;
            yield return Wipe(true,direction,profile);
        }

        RestoreVisuals();
        revealing=false;
        loadingCanvas.enabled=false;
        loadingTextGroup.alpha=0f;
        running=null;
    }
}
