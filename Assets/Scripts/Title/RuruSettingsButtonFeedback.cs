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
    private TMPro.TMP_Text[] actionCaptions;
    private bool hover,pressed;
    private float submitUntil;
    private bool keyboardSelected,persistentSelected;
    internal bool HoldsSelectedAppearance => face!=null&&
        (persistentSelected||keyboardSelected||
         (face.sprite!=null&&face.sprite.name.EndsWith("_Selected",System.StringComparison.Ordinal)));

    // The logical selection is independent of pointer focus. This also
    // covers locked story rows which must retain their locked base artwork.
    public static void SetPersistentSelection(Button button,bool selected)
    {
        var feedback=button!=null?button.GetComponent<RuruSettingsButtonFeedback>():null;
        if(feedback==null)return;
        if(feedback.persistentSelected!=selected)
        {
            feedback.persistentSelected=selected;
            feedback.face?.SetVerticesDirty();
        }
        feedback.Refresh();
    }
    public static void SetKeyboardSelected(Button button,bool selected)
    {
        var feedback=button!=null?button.GetComponent<RuruSettingsButtonFeedback>():null;
        if(feedback!=null)
        {
            if(feedback.keyboardSelected!=selected)feedback.face?.SetVerticesDirty();
            feedback.keyboardSelected=selected;feedback.Refresh();
        }
    }
    private static Sprite StateSprite(Sprite basis,string state)
    {
        if(basis==null)return null;
        string name=basis.name;
        if(name.StartsWith("10_Tab_"))return RuruSettingsPopLayout.Asset("10_Tab_"+state);
        if(name.StartsWith("02_Action_"))return RuruSettingsPopLayout.Asset("02_Action_"+state);
        if(name.StartsWith("C04_Action_"))return Resources.Load<Sprite>("RuruArt/UI/Story/Common/C04_Action_"+state);
        if(name.StartsWith("L04_Row_"))
        {
            if(name=="L04_Row_Locked")return null;
            if(state=="Disabled")state="Locked";
            if(state=="Normal")return basis;
            return Resources.Load<Sprite>("RuruArt/UI/Story/Library/L04_Row_"+state);
        }
        if(name.StartsWith("D05_Utility_"))return Resources.Load<Sprite>("RuruArt/UI/Story/Dialogue/D05_Utility_"+state);
        return null;
    }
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
        feedback.actionCaptions=null;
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
        RuruButtonHoverZoom.Attach(button);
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
        // Selected always wins over hover/press, but a genuinely disabled
        // control still uses its disabled appearance. Focus alone does not
        // commit the selection or alter any saved setting.
        bool hold=HoldsSelectedAppearance;
        string state=!button.IsInteractable()?"Disabled":
            hold?(keyboardSelected&&!persistentSelected?"Selected":null):
            pressed||Time.unscaledTime<submitUntil?"Pressed":hover?"Hover":null;
        var sprite=state!=null?StateSprite(face.sprite,state):null;
        if(face.overrideSprite!= (sprite!=null?sprite:face.sprite))face.overrideSprite=sprite;
        // A mint/lavender progress tint must never leak into hover, press
        // or selected sprite states.
        if(face.sprite!=null&&face.sprite.name.StartsWith("L04_Row_"))
        {
            var visible=face.overrideSprite!=null?face.overrideSprite:face.sprite;
            Color color=RuruStoryLibraryUI.EpisodeRowTint(visible.name);
            if(face.color!=color)face.color=color;
        }
        var visibleFace=face.overrideSprite!=null?face.overrideSprite:face.sprite;
        if(visibleFace!=null&&(visibleFace.name.StartsWith("02_Action_")||visibleFace.name.StartsWith("C04_Action_")))
        {
            // The actual normal/selected/pressed PNGs have cream or pink
            // faces. Dark ink has stronger contrast than white on them.
            if(face.color!=Color.white)face.color=Color.white;
            if(actionCaptions==null||actionCaptions.Length==0)actionCaptions=button.GetComponentsInChildren<TMPro.TMP_Text>(true);
            var shortcut=button.transform.Find("ShortcutKey");
            foreach(var label in actionCaptions)
            {
                if(label==null)continue;
                // ShortcutKey is the dark keycap Image; its TMP child is named Key.
                // Keep its authored light foreground in every button state.
                bool isShortcut=shortcut!=null&&label.transform.IsChildOf(shortcut);
                Color desired=isShortcut?(Color)new Color32(235,223,249,255):RuruConsoleUI.Ink;
                if(label.color!=desired)label.color=desired;
            }
        }
        if(StateSprite(face.sprite,"Normal")!=null)
        {
            face.canvasRenderer.SetColor(Color.white);
            return;
        }
        bool locked=face.sprite!=null&&face.sprite.name=="L04_Row_Locked";
        Color tint=!button.IsInteractable()?(Color)DisabledColor:
            hold?Color.white:
            pressed||Time.unscaledTime<submitUntil?(locked?new Color32(184,173,202,255):PressColor):
            hover?(locked?new Color32(235,217,255,255):HoverColor):Color.white;
        face.canvasRenderer.SetColor(tint);
    }
    private void OnApplicationFocus(bool focused)
    {
        if(!focused){hover=pressed=false;submitUntil=0f;Refresh();}
    }
    private void OnDisable()
    {
        hover=pressed=false;submitUntil=0f;
        if(face!=null){face.overrideSprite=null;face.canvasRenderer.SetColor(Color.white);}
    }
}
