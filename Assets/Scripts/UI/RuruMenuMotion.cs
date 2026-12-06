using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// Feedback for ordinary UI buttons only. Specialized title/category/pause
// animators retain ownership. The root RectTransform and hit area never move.
[DisallowMultipleComponent]
public sealed class RuruMenuMotion : MonoBehaviour, IPointerEnterHandler,
    IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISubmitHandler
{
    private Button button;
    private RuruMenuFaceMotion mesh;
    private RectTransform caption;
    private Vector3 captionRest, captionApplied;
    private bool hasCaption, hover, pressed, keyboardChoice, accepted;
    private float pulse, compression, highlight;
    public static bool Effects => SaveManager.Instance==null ||
        SaveManager.Instance.Data==null || SaveManager.Instance.Data.effectDisplay;

    public static void AttachTree(Transform root)
    {
        if(!Application.isPlaying||root==null)return;
        foreach(var button in root.GetComponentsInChildren<Button>(true)) Attach(button);
    }

    public static RuruMenuMotion Attach(Button button)
    {
        if(!Application.isPlaying||button==null)return null;
        RuruSfx.Attach(button);
        var existing=button.GetComponent<RuruMenuMotion>();
        if(existing!=null)return existing;
        if(button.GetComponent<TitleButtonAnimation>()!=null ||
           button.GetComponent<SettingsCategoryButtonAnimation>()!=null ||
           button.GetComponent<UIHoverScale>()!=null ||
           button.name=="ResumeFromPause"||button.name=="RestartFromPause"||
           button.name=="SongSelectFromPause")return null;
        var motion=button.gameObject.AddComponent<RuruMenuMotion>();
        motion.Bind(button);
        return motion;
    }

    private void Bind(Button value)
    {
        button=value;
        // The targetGraphic can be a separate child (baked song rows).
        if(button.targetGraphic is Image image)
        {
            mesh=image.GetComponent<RuruMenuFaceMotion>();
            if(mesh==null)mesh=image.gameObject.AddComponent<RuruMenuFaceMotion>();
            mesh.Owner=this;
        }
        else if(button.targetGraphic is TMP_Text text && !text.raycastTarget &&
                text.transform!=button.transform)
        {
            caption=text.rectTransform;
            captionApplied=captionRest=caption.localScale;
            hasCaption=true;
        }
        button.onClick.AddListener(ClickPulse);
    }

    public static void Pulse(Button button)
    {
        var motion=Attach(button);
        if(motion!=null)motion.ClickPulse();
    }

    public static void Accept(Button button)
    {
        var motion=Attach(button);
        if(motion!=null){motion.accepted=true;motion.ClickPulse();}
    }

    public static void KeyboardChoice(Button button,bool selected)
    {
        var motion=Attach(button);
        if(motion!=null)motion.keyboardChoice=selected;
    }

    private void ClickPulse()
    {
        if(!isActiveAndEnabled||!Effects)return;
        pulse=.23f;
        compression=Mathf.Max(compression,.45f);
        if(mesh!=null)mesh.SetDirty();
    }
    public void OnPointerEnter(PointerEventData e){hover=true;}
    public void OnPointerExit(PointerEventData e){hover=pressed=false;}
    public void OnPointerDown(PointerEventData e)
    {
        if(e.button==PointerEventData.InputButton.Left && button!=null && button.IsInteractable())
            {pressed=true;if(Effects){compression=Mathf.Max(compression,.45f);if(mesh!=null)mesh.SetDirty();}}
    }
    public void OnPointerUp(PointerEventData e)
    {
        if(e.button==PointerEventData.InputButton.Left)pressed=false;
    }
    public void OnSubmit(BaseEventData e){if(button!=null&&button.IsInteractable())ClickPulse();}

    // A short non-overshooting tween. A reversed/rapid action continues from
    // its current visual value; it cannot accumulate scale or translation.
    public static float Follow(float current,float target,float dt,float seconds)
        => Mathf.MoveTowards(current,target,Mathf.Max(0f,dt)/Mathf.Max(.001f,seconds));

    // Pure presentation curves. Never use them for chart time, input gates
    // or collision positions. A small bounded overshoot belongs only to art.
    public static float LandingProgress(float progress,float overshoot)
    {
        float t=Mathf.Clamp01(progress);
        if(t<=0f)return 0f;
        if(t>=1f)return 1f;
        float peak=1f+Mathf.Clamp(overshoot,0f,.30f);
        if(t<=.70f)
        {
            float u=t/.70f;
            return peak*(1f-Mathf.Pow(1f-u,3f));
        }
        return Mathf.Lerp(peak,1f,Mathf.SmoothStep(0f,1f,(t-.70f)/.30f));
    }

    public static float TravelProgress(float progress)
    {
        float t=Mathf.Clamp01(progress);
        // Bounded; safe for adjacent carousel rectangles and opaque mattes.
        float smooth=t*t*(3f-2f*t);
        float smoother=t*t*t*(10f+t*(-15f+6f*t));
        return Mathf.Lerp(smooth,smoother,.45f);
    }

    public static float BrowseProgress(float progress)
    {
        float t=Mathf.Clamp01(progress);
        return Mathf.Lerp(t*t*(3f-2f*t),1f-Mathf.Pow(1f-t,3f),.45f);
    }

    private void LateUpdate()
    {
        if(button==null)return;
        if(accepted&&!SceneLoadingTransition.IsLoading)accepted=false;
        bool enabledNow=button.IsInteractable();
        if(!enabledNow||!Application.isFocused)pressed=false;
        if(!Application.isFocused){hover=false;pulse=0f;}
        if(pressed&&!Input.GetMouseButton(0))pressed=false;
        float dt=Time.unscaledDeltaTime;
        bool effects=Effects;
        bool focus=enabledNow&&(hover||keyboardChoice||
            (button.navigation.mode!=Navigation.Mode.None&&EventSystem.current!=null&&
             EventSystem.current.currentSelectedGameObject==gameObject));
        bool activePress=enabledNow&&(pressed||pulse>.16f);
        float oldCompression=compression, oldHighlight=highlight;
        compression=effects?Follow(compression,activePress?1f:0f,dt,activePress?.055f:.23f):0f;
        highlight=effects?Follow(highlight,accepted||focus||pulse>0f&&enabledNow?1f:0f,dt,.18f):0f;
        pulse=Mathf.Max(0f,pulse-dt);
        if(mesh!=null&&(oldCompression!=compression||oldHighlight!=highlight))mesh.SetDirty();
        if(hasCaption&&caption!=null)
        {
            // Only the non-raycast caption, not its button/hit rectangle.
            // Respect any externally authored scale update.
            if(caption.localScale!=captionApplied)captionRest=caption.localScale;
            // Only the decorative, non-raycast caption gets the short press response.
            captionApplied=captionRest*(effects?1f-.035f*compression:1f);
            caption.localScale=captionApplied;
        }
    }

    private bool HoldsSelectedFace
    {
        get
        {
            var feedback=button!=null?button.GetComponent<RuruSettingsButtonFeedback>():null;
            return feedback!=null&&feedback.HoldsSelectedAppearance;
        }
    }
    // The common hover mesh owns compression for the whole button now.
    internal Vector2 FaceScale => Vector2.one;
    internal float FaceBrightness => HoldsSelectedFace?1f:button!=null&&button.transition==Selectable.Transition.None
        ? 1f+.09f*highlight-.11f*compression : 1f+.045f*highlight;

    private void OnDisable()
    {
        hover=pressed=keyboardChoice=accepted=false;
        pulse=compression=highlight=0f;
        if(mesh!=null)mesh.SetDirty();
        if(hasCaption&&caption!=null&&caption.localScale==captionApplied)
            caption.localScale=captionApplied=captionRest;
    }
    private void OnDestroy(){if(button!=null)button.onClick.RemoveListener(ClickPulse);}
}
