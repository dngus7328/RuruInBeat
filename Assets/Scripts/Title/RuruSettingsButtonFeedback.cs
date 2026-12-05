using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Scoped to the supplied settings UI. Keep normal/selected base sprites and
// existing Button listeners; do not let Selectable's Selected state mask hover.
[DisallowMultipleComponent]
public sealed class RuruSettingsButtonFeedback : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
    IPointerUpHandler, ISubmitHandler
{
    private Button button;
    private Image face;
    private bool hover,pressed;
    private float submitUntil;
    public static readonly Color32 HoverColor=new Color32(255,155,211,255);
    public static readonly Color32 PressColor=new Color32(205,85,155,255);
    public static readonly Color32 DisabledColor=new Color32(139,131,145,255);

    public static void Attach(Button button)
    {
        if(button==null||!(button.targetGraphic is Image image))return;
        var feedback=button.GetComponent<RuruSettingsButtonFeedback>();
        if(feedback==null)feedback=button.gameObject.AddComponent<RuruSettingsButtonFeedback>();
        feedback.button=button;
        feedback.face=image;
        // Old sprites used large transparent margins. Their serialized raycast
        // inset must not survive when the supplied compact face is installed.
        image.raycastPadding=Vector4.zero;
        // The supplied sprites are intentionally non-readable. The default
        // alpha threshold is already zero; even assigning zero can throw in
        // this Unity version. Rectangular hit testing needs no pixel access.
        image.raycastTarget=true;
        // Old hover animation scales the actual clickable rectangle. Keep
        // input geometry fixed while the new feedback changes only the art.
        var old=button.GetComponent<UIHoverScale>();
        if(old!=null){old.StopAllCoroutines();old.enabled=false;button.transform.localScale=Vector3.one;}
        button.transition=Selectable.Transition.None;
        image.overrideSprite=null;
        image.CrossFadeColor(Color.white,0f,true,true);
        feedback.Refresh();
    }

    public void OnPointerEnter(PointerEventData e){hover=true;Refresh();}
    public void OnPointerExit(PointerEventData e){hover=false;pressed=false;Refresh();}
    public void OnPointerDown(PointerEventData e)
    {
        if(e.button==PointerEventData.InputButton.Left&&button!=null&&button.IsInteractable())
        {pressed=true;Refresh();}
    }
    public void OnPointerUp(PointerEventData e)
    {
        if(e.button==PointerEventData.InputButton.Left){pressed=false;Refresh();}
    }
    public void OnSubmit(BaseEventData e)
    {
        if(button!=null&&button.IsInteractable()){submitUntil=Time.unscaledTime+.12f;Refresh();}
    }
    private void LateUpdate()=>Refresh();
    private void Refresh()
    {
        if(face==null||button==null)return;
        Color tint=!button.IsInteractable()?(Color)DisabledColor:
            pressed||Time.unscaledTime<submitUntil?(Color)PressColor:
            hover?(Color)HoverColor:Color.white;
        face.canvasRenderer.SetColor(tint);
    }
    private void OnApplicationFocus(bool focused)
    {
        if(!focused){hover=pressed=false;submitUntil=0f;Refresh();}
    }
    private void OnDisable()
    {
        hover=pressed=false;submitUntil=0f;
        if(face!=null)face.canvasRenderer.SetColor(Color.white);
    }
}
