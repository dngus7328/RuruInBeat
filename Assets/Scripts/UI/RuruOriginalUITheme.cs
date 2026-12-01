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
    private static readonly Color Cream = new Color32(247, 244, 238, 255);
    private static readonly Color Surface = new Color32(32, 28, 44, 245);
    private static readonly Color Edge = new Color32(148, 135, 171, 230);
    private static readonly Color RowFill = new Color32(57, 50, 72, 255);
    private static readonly Color PrimaryFill = new Color32(88, 72, 108, 255);

    public static RectTransform Build(Transform panel)
    {
        var scrim = panel.GetComponent<Image>();
        if (scrim != null) { scrim.sprite = null; scrim.color = new Color(24f/255f,20f/255f,36f/255f,.48f); }
        var area = RuruConsoleUI.Region(panel, "PauseSideMenu", .82f, .5f, .82f, .5f);
        area.sizeDelta = new Vector2(480f, 416f);
        area.anchoredPosition = Vector2.zero;
        RuruConsoleUI.Text(area, "PauseHeading", "일시정지", 40f/480f, 336f/416f, 440f/480f, 392f/416f, 46f, Cream);
        for (int i = 0; i < Names.Length; i++)
        {
            float top = (312f - i * 104f) / 416f;
            var row = RuruConsoleUI.Region(area, Names[i], 40f/480f, top - 80f/416f, 440f/480f, top);
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = i == 0 ? PrimaryFill : RowFill;
            hit.raycastTarget = true;
            var label = RuruConsoleUI.Text(row, "ButtonText", Labels[i], .09f, 0f, .96f, 1f, 36f, Cream);
            label.overflowMode = TextOverflowModes.Overflow;
            label.fontSizeMin = 28f;
            row.gameObject.AddComponent<Button>().targetGraphic = label;
        }
        return area;
    }

    public static void Prepare(RectTransform area)
    {
        if (area == null || area.name != "PauseSideMenu") return;
        EnsureSurface(area);
        for (int i = 0; i < Names.Length; i++)
        {
            var row = area.Find(Names[i]) as RectTransform;
            if (row == null) continue;
            var button = row.GetComponent<Button>();
            var label = row.Find("ButtonText")?.GetComponent<TMP_Text>();
            if (button == null || label == null) continue;
            // Restore all three labels before registering the staggered animation.
            row.gameObject.SetActive(true);
            label.gameObject.SetActive(true);
            label.enabled = true;
            label.text = Labels[i];
            label.color = Cream;
            label.maskable = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.canvasRenderer.SetAlpha(1f);
            var hit = row.GetComponent<Image>();
            if (hit != null) { hit.enabled = true; hit.raycastTarget = true; hit.color = i == 0 ? PrimaryFill : RowFill; }
            button.targetGraphic = label;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f,.68f,.82f,1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.78f,.68f,.92f,1f);
            colors.fadeDuration = .10f;
            button.colors = colors;
            var marker = row.Find("HoverMark") as RectTransform;
            if (marker == null)
            {
                marker = RuruConsoleUI.Region(row, "HoverMark", .025f, .5f, .025f, .5f);
                marker.sizeDelta = new Vector2(12f, 12f);
                marker.anchoredPosition = new Vector2(-4f, 0f);
                // Two short strokes, not an extra interactive control.
                var a = RuruConsoleUI.Strip(marker, "Upper", .15f,.55f,.85f,.72f, RuruConsoleUI.Rose);
                var b = RuruConsoleUI.Strip(marker, "Lower", .15f,.28f,.85f,.45f, RuruConsoleUI.Rose);
                a.rectTransform.localEulerAngles = new Vector3(0f,0f,-35f);
                b.rectTransform.localEulerAngles = new Vector3(0f,0f,35f);
                var group = marker.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }
    }

    private static void EnsureSurface(RectTransform area)
    {
        if (area.Find("PauseBorder") == null)
            RuruConsoleUI.Strip(area, "PauseBorder", 0f, 0f, 1f, 1f, Edge).transform.SetAsFirstSibling();
        if (area.Find("PauseSurface") == null)
            RuruConsoleUI.Strip(area, "PauseSurface", 2f/480f, 2f/416f, 478f/480f, 414f/416f, Surface).transform.SetSiblingIndex(1);
        if (area.Find("PauseDivider") == null)
            RuruConsoleUI.Strip(area, "PauseDivider", 40f/480f, 324f/416f, 440f/480f, 326f/416f, new Color32(148,135,171,166)).transform.SetSiblingIndex(2);
    }

    public static void UpdateFeedback(RectTransform area, bool canClick)
    {
        if (area == null || !area.gameObject.activeInHierarchy) return;
        var canvas = area.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        foreach (string name in Names)
        {
            var row = area.Find(name) as RectTransform;
            if (row == null) continue;
            var mark = row.Find("HoverMark") as RectTransform;
            if (mark == null) continue;
            var group = mark.GetComponent<CanvasGroup>();
            var button = row.GetComponent<Button>();
            var hit = row.GetComponent<Image>();
            bool hover = canClick && button != null && button.IsInteractable() &&
                RectTransformUtility.RectangleContainsScreenPoint(row, Input.mousePosition, cam);
            if (hit != null)
            {
                Color normal = name == Names[0] ? PrimaryFill : RowFill;
                Color target = hover ? new Color32(110, 87, 136, 255) : normal;
                hit.color = canClick ? Color.Lerp(hit.color, target, Mathf.Clamp01(Time.unscaledDeltaTime * 15f)) : normal;
            }
            if (group != null) group.alpha = canClick ? Mathf.MoveTowards(group.alpha, hover ? 1f : 0f, Time.unscaledDeltaTime * 10f) : 0f;
            mark.anchoredPosition = new Vector2(canClick ? Mathf.MoveTowards(mark.anchoredPosition.x, hover ? 0f : -4f, Time.unscaledDeltaTime * 40f) : -4f, 0f);
        }
    }
}
