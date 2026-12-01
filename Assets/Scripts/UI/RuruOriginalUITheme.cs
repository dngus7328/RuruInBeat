using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Events;

/// <summary>
/// Shared references to the project's existing, user-authored TitleUI sprites.
/// These assets remain in Assets/Image/TitleUI and keep their original GUIDs.
///
/// The theme asset lives under Resources so runtime-created screens can reuse
/// the same illustrations without duplicating or restyling any PNG.
/// </summary>
[CreateAssetMenu(menuName = "Ruru In Beat/Original UI Theme",
    fileName = "RuruOriginalUITheme")]
public sealed class RuruOriginalUITheme : ScriptableObject
{
    [Header("Existing TitleUI artwork - no generated replacements")]
    public Sprite titleButton;
    public Sprite selectedCategory;
    public Sprite confirmationPanel;
    public TMP_FontAsset interfaceFont;
    public TMP_FontAsset displayFont;

    [Header("Original dialogue portraits")]
    public Sprite[] luluDialoguePortraits;
    public Sprite[] pinoDialoguePortraits;
}


/// <summary>Hand-drawn pixel geometry for the matte handheld-console interface.
/// Each independent sprite is nine-sliced; text and button states stay live.</summary>
public static class RuruConsoleUI
{
    public static readonly Color Ink = new Color32(36, 29, 52, 255);
    public static readonly Color Paper = new Color32(241, 235, 249, 255);
    public static readonly Color Muted = new Color32(191, 180, 211, 255);
    public static readonly Color Lilac = new Color32(192, 172, 229, 255);
    public static readonly Color Mint = new Color32(157, 222, 201, 255);
    public static readonly Color Rose = new Color32(247, 166, 183, 255);
    private static Sprite shell, inset, mainKey, altKey;
    public static Sprite Shell => shell != null ? shell : (shell = Draw("StudioPanel", new Color32(48,39,66,255),new Color32(133,112,170,255),new Color32(69,56,91,255)));
    public static Sprite Inset => inset != null ? inset : (inset = Draw("StudioInset",new Color32(35,29,49,255),new Color32(91,77,116,255),new Color32(44,36,62,255)));
    public static Sprite MainKey => mainKey != null ? mainKey : (mainKey = Draw("StudioPrimary",new Color32(193,174,228,255),new Color32(227,215,247,255),new Color32(165,143,207,255)));
    public static Sprite AltKey => altKey != null ? altKey : (altKey = Draw("StudioSecondary",new Color32(64,52,86,255),new Color32(135,115,170,255),new Color32(49,40,70,255)));

    // A clipped-corner contour with a two-pixel outer stroke and a quiet
    // inner bevel. The center is flat; no glow, gradient or baked lettering.
    private static bool Inside(float x,float y,float insetPx)
    {
        float d = Mathf.Min(Mathf.Min(x,y), Mathf.Min(64f-x,64f-y));
        float c = Mathf.Min(Mathf.Min(x+y,64f-x+y),Mathf.Min(x+64f-y,128f-x-y));
        return d >= insetPx && c >= 11f + insetPx * 1.414214f;
    }

    private static Sprite Draw(string name, Color32 fill, Color32 edge, Color32 lip)
    {
        Sprite imported=Resources.Load<Sprite>("RuruArt/UI/"+name);
        if(imported!=null) return imported;
        const int size=64;
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
        texture.name=name;
        texture.hideFlags=HideFlags.HideAndDontSave;
        texture.wrapMode=TextureWrapMode.Clamp;
        texture.filterMode=FilterMode.Bilinear;
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            int coverage=0; Color rgb=Color.clear;
            for(int sy=0;sy<2;sy++)
            for(int sx=0;sx<2;sx++)
            {
                float u=x+.25f+sx*.5f, v=y+.25f+sy*.5f;
                if(!Inside(u,v,0)) continue;
                coverage++;
                rgb += (Color)(!Inside(u,v,2) ? edge : !Inside(u,v,4) ? lip : fill);
            }
            if(coverage>0)
            {
                rgb /= coverage; rgb.a=coverage/4f;
                pixels[y*size+x]=rgb;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        Sprite sprite=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect,new Vector4(16,16,16,16));
        sprite.name=name;
        sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }

    public static RectTransform Region(Transform parent,string name,float l,float b,float r,float t)
    {
        var go=new GameObject(name,typeof(RectTransform));
        go.layer=parent.gameObject.layer;
        var rt=go.GetComponent<RectTransform>();
        rt.SetParent(parent,false);
        rt.anchorMin=new Vector2(l,b); rt.anchorMax=new Vector2(r,t);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        RuruEditableUILayout.Apply(rt,true);
        return rt;
    }
    public static RectTransform Stage(Transform parent,string name)
    {
        var rt=Region(parent,name,0,0,1,1);
        var fit=rt.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio=16f/9f;
        return rt;
    }
    public static Image Frame(Transform parent,string name,float l,float b,float r,float t,Sprite sprite)
    {
        var image=Region(parent,name,l,b,r,t).gameObject.AddComponent<Image>();
        image.sprite=sprite; image.type=Image.Type.Sliced;
        image.raycastTarget=false; RuruEditableUILayout.Apply(image.rectTransform); return image;
    }
    public static Image Strip(Transform parent,string name,float l,float b,float r,float t,Color color)
    {
        var image=Region(parent,name,l,b,r,t).gameObject.AddComponent<Image>();
        image.color=color; image.raycastTarget=false; RuruEditableUILayout.Apply(image.rectTransform); return image;
    }
    public static TMP_FontAsset Font(bool display=false)
    {
        var theme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        if(theme!=null)
        {
            var f=theme.interfaceFont; // All visible text uses the approved Paperlogy-7Bold asset.
            if(f!=null) return f;
        }
        return TMP_Settings.defaultFontAsset;
    }
    public static TMP_Text Text(Transform parent,string name,string value,float l,float b,float r,float t,float size,Color color,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft,bool display=false)
    {
        var label=Region(parent,name,l,b,r,t).gameObject.AddComponent<TextMeshProUGUI>();
        label.font=Font(display);
        label.text=value; label.color=color; label.alignment=alignment;
        label.enableWordWrapping=false; label.enableAutoSizing=true;
        label.fontSize=size; label.fontSizeMin=size*.50f; label.fontSizeMax=size;
        label.overflowMode=TextOverflowModes.Ellipsis; label.raycastTarget=false;
        RuruEditableUILayout.Apply(label.rectTransform);
        return label;
    }
    public static Button Key(Transform parent,string name,string title,float l,float b,float r,float t,bool primary,UnityAction action)
    {
        var image=Frame(parent,name,l,b,r,t,primary ? MainKey : AltKey);
        image.raycastTarget=true;
        var button=image.gameObject.AddComponent<Button>();
        button.targetGraphic=image;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        var colors=button.colors;
        colors.normalColor=Color.white; colors.highlightedColor=new Color(.91f,.94f,1f);
        colors.pressedColor=new Color(.72f,.72f,.83f); colors.selectedColor=colors.highlightedColor;
        colors.fadeDuration=.09f; button.colors=colors;
        Text(image.transform,"Caption",title,.06f,.12f,.94f,.88f,30,primary ? Ink : Paper,TextAlignmentOptions.Center);
        button.onClick.AddListener(action);
        RuruEditableUILayout.Apply(image.rectTransform);
        return button;
    }
}


// Shared text-only pause layout. Authored scene controls keep their own
// RectTransforms and serialized callbacks; only legacy empty panels are built.
public static class RuruPauseMenuVisual
{
    private static readonly string[] Names = { "ResumeFromPause", "RestartFromPause", "SongSelectFromPause" };
    private static readonly string[] Labels = { "계속하기", "다시 도전", "곡 선택" };
    private static readonly Color Cream = new Color32(252,234,226,255);
    private static readonly Color Ink = new Color32(36,29,52,255);
    private static readonly Color Rule = new Color32(200,173,191,255);
    private static readonly Color PanelTint = new Color(.94f,.96f,.98f,1f);
    private static readonly Color Rose = new Color32(247,166,183,255);
    private static readonly Color HoverPrimary = new Color32(73,52,84,255);
    private static readonly Color HoverSecondary = new Color32(244,216,224,255);
    private static readonly Color PressPrimary = new Color32(88,63,104,255);
    private static readonly Color PressSecondary = new Color32(236,193,208,255);
    private static Sprite panelSprite, rowSprite, markSprite;
    private static Sprite PanelSprite => panelSprite != null ? panelSprite : (panelSprite = Resources.Load<Sprite>("RuruArt/UI/PauseMenuSurface"));
    private static Sprite RowSprite => rowSprite != null ? rowSprite : (rowSprite = Resources.Load<Sprite>("RuruArt/UI/PauseMenuRow"));
    private static Sprite MarkSprite => markSprite != null ? markSprite : (markSprite = Resources.Load<Sprite>("RuruArt/UI/PauseMenuHoverArc"));

    public static RectTransform Build(Transform panel)
    {
        var scrim = panel.GetComponent<Image>();
        if (scrim != null) { scrim.sprite = null; scrim.color = new Color(24f/255f,20f/255f,36f/255f,.48f); }
        var area = RuruConsoleUI.Region(panel, "PauseSideMenu", 1f, .5f, 1f, .5f);
        area.pivot = new Vector2(1f,.5f);
        area.sizeDelta = new Vector2(440f,360f);
        area.anchoredPosition = new Vector2(-86f,0f);
        RuruConsoleUI.Text(area,"PauseHeading","일시정지",32f/440f,286f/360f,408f/440f,334f/360f,36f,Ink).fontSizeMin=28f;
        for(int i=0;i<Names.Length;i++)
        {
            float top=(260f-i*80f)/360f;
            var row=RuruConsoleUI.Region(area,Names[i],32f/440f,top-64f/360f,408f/440f,top);
            var hit=row.gameObject.AddComponent<Image>();
            hit.raycastTarget=true;
            var label=RuruConsoleUI.Text(row,"ButtonText",Labels[i],.12f,0f,.88f,1f,30f,i==0?Cream:Ink,TextAlignmentOptions.Center);
            label.overflowMode=TextOverflowModes.Overflow;
            label.fontSizeMin=24f;
            row.gameObject.AddComponent<Button>().targetGraphic=label;
        }
        return area;
    }

    public static void Prepare(RectTransform area)
    {
        if(area==null || area.name!="PauseSideMenu")return;
        EnsureSurface(area);
        for(int i=0;i<Names.Length;i++)
        {
            var row=area.Find(Names[i]) as RectTransform;
            if(row==null)continue;
            var button=row.GetComponent<Button>();
            var label=row.Find("ButtonText")?.GetComponent<TMP_Text>();
            if(button==null||label==null)continue;
            row.gameObject.SetActive(true);
            label.gameObject.SetActive(true);
            label.enabled=true;
            label.text=Labels[i];
            label.color=i==0?Cream:Ink;
            label.maskable=false;
            label.overflowMode=TextOverflowModes.Overflow;
            label.raycastTarget=false;
            label.canvasRenderer.SetAlpha(1f);
            var hit=row.GetComponent<Image>();
            if(hit!=null)
            {
                hit.enabled=true;
                hit.raycastTarget=true;
                hit.sprite=RowSprite;
                hit.type=Image.Type.Sliced;
                hit.color=i==0?Ink:Color.clear;
            }
            button.targetGraphic=label;
            button.transition=Selectable.Transition.None;
            var mark=row.Find("HoverMark") as RectTransform;
            if(mark==null)
            {
                mark=RuruConsoleUI.Region(row,"HoverMark",.06f,.5f,.06f,.5f);
                mark.sizeDelta=new Vector2(12f,12f);
                mark.anchoredPosition=Vector2.zero;
                var image=mark.gameObject.AddComponent<Image>();
                image.sprite=MarkSprite;
                image.color=i==0?Rose:Ink;
                image.raycastTarget=false;
                var group=mark.gameObject.AddComponent<CanvasGroup>();
                group.alpha=0f;
                group.interactable=false;
                group.blocksRaycasts=false;
            }
        }
    }

    private static void EnsureSurface(RectTransform area)
    {
        if(area.Find("PauseBorder")==null)
        {
            var border=RuruConsoleUI.Frame(area,"PauseBorder",0f,0f,1f,1f,PanelSprite);
            border.color=PanelTint;
            border.transform.SetAsFirstSibling();
        }
        if(area.Find("PauseDivider")==null)
            RuruConsoleUI.Strip(area,"PauseDivider",32f/440f,276f/360f,380f/440f,277f/360f,Rule).transform.SetSiblingIndex(1);
        if(area.Find("PauseRhythmLong")==null)
            RuruConsoleUI.Strip(area,"PauseRhythmLong",384f/440f,275f/360f,400f/440f,277f/360f,Ink).transform.SetSiblingIndex(2);
        if(area.Find("PauseRhythmShort")==null)
            RuruConsoleUI.Strip(area,"PauseRhythmShort",404f/440f,275f/360f,410f/440f,277f/360f,Ink).transform.SetSiblingIndex(3);
        if(area.Find("PauseSecondaryDivider")==null)
            RuruConsoleUI.Strip(area,"PauseSecondaryDivider",32f/440f,108f/360f,408f/440f,109f/360f,Rule).transform.SetSiblingIndex(4);
    }

    public static void UpdateFeedback(RectTransform area,bool canClick)
    {
        if(area==null||!area.gameObject.activeInHierarchy)return;
        var canvas=area.GetComponentInParent<Canvas>();
        Camera cam=canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
        for(int i=0;i<Names.Length;i++)
        {
            var row=area.Find(Names[i]) as RectTransform;
            if(row==null)continue;
            var mark=row.Find("HoverMark") as RectTransform;
            var group=mark!=null?mark.GetComponent<CanvasGroup>():null;
            var label=row.Find("ButtonText")?.GetComponent<TMP_Text>();
            var hit=row.GetComponent<Image>();
            var button=row.GetComponent<Button>();
            bool enabled=button!=null&&button.IsInteractable();
            bool hover=canClick&&enabled&&RectTransformUtility.RectangleContainsScreenPoint(row,Input.mousePosition,cam);
            bool focus=canClick&&enabled&&UnityEngine.EventSystems.EventSystem.current!=null&&
                UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject==row.gameObject;
            bool active=hover||focus;
            bool pressed=hover&&Input.GetMouseButton(0);
            Color normal=i==0?Ink:new Color(0f,0f,0f,0f);
            Color target=pressed?(i==0?PressPrimary:PressSecondary):active?(i==0?HoverPrimary:HoverSecondary):normal;
            if(hit!=null)hit.color=canClick?Color.Lerp(hit.color,target,Mathf.Clamp01(Time.unscaledDeltaTime*15f)):normal;
            if(group!=null)group.alpha=canClick?Mathf.MoveTowards(group.alpha,active?1f:0f,Time.unscaledDeltaTime*10f):0f;
            if(label!=null)
            {
                Color text=i==0?Cream:Ink;
                if(!enabled&&canClick)text.a=.45f;
                label.color=text;
                var rt=label.rectTransform;
                rt.anchoredPosition=new Vector2(canClick?Mathf.MoveTowards(rt.anchoredPosition.x,active?-4f:0f,Time.unscaledDeltaTime*40f):0f,0f);
                float scale=canClick?Mathf.MoveTowards(rt.localScale.x,pressed?.98f:1f,Time.unscaledDeltaTime*.25f):1f;
                rt.localScale=Vector3.one*scale;
            }
        }
    }
}
