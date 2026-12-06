using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TitleIntroAnimation : MonoBehaviour
{
    [Header("´ë»ó")]
    [SerializeField] private CanvasGroup logoGroup;
    [SerializeField] private RectTransform logoRect;

    [SerializeField] private CanvasGroup startGroup;
    [SerializeField] private RectTransform startRect;

    [SerializeField] private CanvasGroup settingsGroup;
    [SerializeField] private RectTransform settingsRect;

    [SerializeField] private CanvasGroup exitGroup;
    [SerializeField] private RectTransform exitRect;

    [Header("¿¬Ãâ")]
    [SerializeField] private float logoMoveDistance = 20f;
    [SerializeField] private float buttonMoveDistance = 18f;

    [SerializeField] private float logoDuration = 0.25f;
    [SerializeField] private float buttonDuration = 0.18f;

    [SerializeField] private float buttonInterval = 0.07f;

    [Header("Title menu layout (reference canvas pixels)")]
    [SerializeField, Min(0f)] private float menuTopGapAdjustment = 0f;
    [SerializeField, Min(1f)] private float menuRowSpacing = 156f;

    [Header("ÀÔ·Â")]
    [SerializeField] private TitleMenuController menuController;

    private const float LogoFloatAmplitude=8f;
    private const float LogoFloatPeriod=2.4f;
    private float logoFloatElapsed;
    private bool introComplete;
    private Vector2 logoTargetPosition;
    private Vector2 startTargetPosition;
    private Vector2 settingsTargetPosition;
    private Vector2 exitTargetPosition;

    // Restore the supplied frame in both the authored and older local scene.
    public static Image EnsureTitleFrame(RectTransform logo)
    {
        if(logo==null||logo.parent==null)return null;
        var parent=logo.parent;
        var background=parent.Find("Background");
        if(background==null)return null;
        var frame=parent.Find("TitleFrame");
        var image=frame!=null?frame.GetComponent<Image>():null;
        var sprite=Resources.Load<Sprite>("RuruArt/UI/Ruru_Title_Frame");
        if(sprite==null)
        {
            if(image!=null&&image.sprite==null)image.enabled=false;
            Debug.LogError("[TitleFrame] Missing RuruArt/UI/Ruru_Title_Frame sprite.");
            return image;
        }
        if(frame==null)
        {
            var go=new GameObject("TitleFrame",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            go.layer=parent.gameObject.layer;
            go.transform.SetParent(parent,false);
            frame=go.transform;
        }
        image=frame.GetComponent<Image>();
        if(image==null)image=frame.gameObject.AddComponent<Image>();
        var rt=image.rectTransform;
        rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
        rt.pivot=new Vector2(.5f,.5f);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        rt.localRotation=Quaternion.identity;rt.localScale=Vector3.one;
        image.sprite=sprite;image.overrideSprite=null;
        image.type=Image.Type.Simple;image.preserveAspect=false;
        image.material=null;image.color=Color.white;image.raycastTarget=false;
        image.canvasRenderer.SetAlpha(1f);
        image.enabled=true;frame.gameObject.SetActive(true);
        int bgIndex=background.GetSiblingIndex();
        frame.SetSiblingIndex(frame.GetSiblingIndex()<bgIndex?bgIndex:bgIndex+1);
        return image;
    }

    private void Awake()
    {
        EnsureTitleFrame(logoRect);
        logoTargetPosition = logoRect.anchoredPosition;
        startTargetPosition = startRect.anchoredPosition;
        settingsTargetPosition = settingsRect.anchoredPosition;
        exitTargetPosition = exitRect.anchoredPosition;

        // Adjust only the existing menu rows, leaving their horizontal positions,
        // the logo, background, hierarchy and scene serialization untouched.
        if (startRect.parent == settingsRect.parent && startRect.parent == exitRect.parent &&
            startRect.anchorMin == settingsRect.anchorMin && startRect.anchorMax == settingsRect.anchorMax &&
            startRect.anchorMin == exitRect.anchorMin && startRect.anchorMax == exitRect.anchorMax)
        {
            startTargetPosition.y -= menuTopGapAdjustment;
            // Keep enough space for the active plate, its upper-right burst,
            // and the next row's hitbox even in an older serialized scene.
            float spacing = Mathf.Max(156f, menuRowSpacing);
            settingsTargetPosition.y = startTargetPosition.y - spacing;
            exitTargetPosition.y = settingsTargetPosition.y - spacing;
        }

        PrepareElement(
            logoGroup,
            logoRect,
            logoTargetPosition + Vector2.down * logoMoveDistance
        );

        PrepareElement(
            startGroup,
            startRect,
            startTargetPosition + Vector2.right * buttonMoveDistance
        );

        PrepareElement(
            settingsGroup,
            settingsRect,
            settingsTargetPosition + Vector2.right * buttonMoveDistance
        );

        PrepareElement(
            exitGroup,
            exitRect,
            exitTargetPosition + Vector2.right * buttonMoveDistance
        );

        if (menuController != null)
        {
            menuController.SetTitleIntroComplete(false);
            menuController.SetInputEnabled(false);
        }
    }

    private void Start()
    {
        StartCoroutine(PlayIntro());
    }

    private IEnumerator PlayIntro()
    {
        bool returning=SceneLoadingTransition.IsLoading;
        while(SceneLoadingTransition.IsLoading&&!SceneLoadingTransition.IsRevealing)
            yield return null;
        if(returning)
        {
            // On a scene return the real logo/menu arrive with the reveal,
            // rather than appearing one at a time after it is already open.
            yield return ReturningIntro();
            yield break;
        }
        yield return AnimateElement(
            logoGroup,
            logoRect,
            logoTargetPosition,
            logoDuration
        );

        yield return AnimateElement(
            startGroup,
            startRect,
            startTargetPosition,
            buttonDuration
        );

        yield return new WaitForSecondsRealtime(buttonInterval);

        yield return AnimateElement(
            settingsGroup,
            settingsRect,
            settingsTargetPosition,
            buttonDuration
        );

        yield return new WaitForSecondsRealtime(buttonInterval);

        yield return AnimateElement(
            exitGroup,
            exitRect,
            exitTargetPosition,
            buttonDuration
        );

        if (menuController != null)
        {
            menuController.SetInputEnabled(true);
            menuController.SelectStartButton();
        }
        CompleteIntro();
    }

    private IEnumerator ReturningIntro()
    {
        var groups=new[]{logoGroup,startGroup,settingsGroup,exitGroup};
        var rects=new[]{logoRect,startRect,settingsRect,exitRect};
        var ends=new[]{logoTargetPosition,startTargetPosition,settingsTargetPosition,exitTargetPosition};
        var starts=new Vector2[rects.Length];
        for(int i=0;i<rects.Length;i++)starts[i]=rects[i].anchoredPosition;
        var save=SaveManager.Instance;
        bool effects=save==null||save.Data==null||save.Data.effectDisplay;
        float duration=effects?.32f:.12f;
        float elapsed=0f;
        while(elapsed<duration)
        {
            for(int i=0;i<groups.Length;i++)
            {
                float t=SceneLoadingTransition.LayerProgress(elapsed/duration,effects?i*.065f:0f);
                groups[i].alpha=t;
                rects[i].anchoredPosition=Vector2.LerpUnclamped(starts[i],ends[i],t);
            }
            yield return null;
            elapsed+=Time.unscaledDeltaTime;
        }
        for(int i=0;i<groups.Length;i++)
        {
            rects[i].anchoredPosition=ends[i];
            groups[i].alpha=1f;
            groups[i].interactable=true;
            groups[i].blocksRaycasts=true;
        }
        while(SceneLoadingTransition.IsLoading)yield return null;
        if(menuController!=null)
        {
            menuController.SetInputEnabled(true);
            menuController.SelectStartButton();
        }
        CompleteIntro();
    }

    private void CompleteIntro()
    {
        // Both entry routes reach this only after every menu group has
        // alpha 1 and its authored target position; return also waits for reveal.
        introComplete=true;
        if(menuController!=null)menuController.SetTitleIntroComplete(true);
    }

    public static float LogoFloatOffset(float elapsed)
        =>LogoFloatAmplitude*Mathf.Sin(elapsed*2f*Mathf.PI/LogoFloatPeriod);

    private void LateUpdate()
    {
        if(!introComplete||logoRect==null)return;
        var save=SaveManager.Instance;
        bool effects=save==null||save.Data==null||save.Data.effectDisplay;
        if(!effects)
        {
            logoFloatElapsed=0f;
            logoRect.anchoredPosition=logoTargetPosition;
            return;
        }
        if(!Application.isFocused||SceneLoadingTransition.IsLoading||
            (menuController!=null&&!menuController.CanFloatLogo))return;
        logoFloatElapsed=Mathf.Repeat(logoFloatElapsed+Time.unscaledDeltaTime,LogoFloatPeriod);
        logoRect.anchoredPosition=logoTargetPosition+Vector2.up*LogoFloatOffset(logoFloatElapsed);
    }

    private void PrepareElement(
        CanvasGroup group,
        RectTransform rect,
        Vector2 startPosition
    )
    {
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        rect.anchoredPosition = startPosition;
    }

    private IEnumerator AnimateElement(
        CanvasGroup group,
        RectTransform rect,
        Vector2 targetPosition,
        float duration
    )
    {
        Vector2 startPosition = rect.anchoredPosition;

        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(timer / duration);

            t = 1f - Mathf.Pow(1f - t, 3f);

            rect.anchoredPosition =
                Vector2.LerpUnclamped(startPosition, targetPosition, t);

            group.alpha = t;

            yield return null;
        }

        rect.anchoredPosition = targetPosition;
        group.alpha = 1f;

        group.interactable = true;
        group.blocksRaycasts = true;
    }
}