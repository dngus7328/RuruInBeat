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
        compression=effects?Follow(compression,activePress?1f:0f,dt,activePress?.075f:.20f):0f;
        highlight=effects?Follow(highlight,accepted||focus||pulse>0f&&enabledNow?1f:0f,dt,.16f):0f;
        pulse=Mathf.Max(0f,pulse-dt);
        if(mesh!=null&&(oldCompression!=compression||oldHighlight!=highlight))mesh.SetDirty();
        if(hasCaption&&caption!=null)
        {
            // Only the non-raycast caption, not its button/hit rectangle.
            // Respect any externally authored scale update.
            if(caption.localScale!=captionApplied)captionRest=caption.localScale;
            captionApplied=captionRest*(1f-.025f*compression);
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
    internal Vector2 FaceScale => HoldsSelectedFace?Vector2.one:new Vector2(1f-.012f*compression,1f-.045f*compression);
    internal float FaceBrightness => HoldsSelectedFace?1f:button!=null&&button.transition==Selectable.Transition.None
        ? 1f+.07f*highlight-.09f*compression : 1f+.035f*highlight;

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
