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

    [Header("Rank-specific result portraits (original Image2 sprites)")]
    public Sprite pinoResultSS;
    public Sprite pinoResultS;
    public Sprite pinoResultA;
    public Sprite pinoResultB;
    public Sprite pinoResultC;
    public Sprite pinoResultF;

    [Header("Song select best-rank badges (original Image2 sprites)")]
    public Sprite songRankSS;
    public Sprite songRankGoldSS;
    public Sprite songRankS;
    public Sprite songRankA;
    public Sprite songRankB;
    public Sprite songRankC;

    public Sprite GetSongSelectRank(int bestScore)
    {
        // Only cleared scores have a badge. Use the result's authoritative
        // thresholds; gold SS starts at 950k, lavender SS is reserved for 1M.
        if(bestScore<600000) return null;
        switch(MouseModeResultFlow.RankForScore(bestScore))
        {
            case "SS": return bestScore >= 1000000 ? songRankSS : songRankGoldSS;
            case "S": return songRankS;
            case "A": return songRankA;
            case "B": return songRankB;
            case "C": return songRankC;
            default: return null;
        }
    }

    public Sprite GetPinoResultPortrait(string rank)
    {
        switch(rank)
        {
            case "SS": return pinoResultSS;
            case "S": return pinoResultS;
            case "A": return pinoResultA;
            case "B": return pinoResultB;
            case "C": return pinoResultC;
            case "F": return pinoResultF;
            default: return null;
        }
    }
}


/// <summary>Hand-drawn pixel geometry for the matte handheld-console interface.
/// Each independent sprite is nine-sliced; text and button states stay live.</summary>
public static class RuruConsoleUI
{
    // Story library is the approved visual reference for every back control.
    public const float StoryBackWidth=172f, StoryBackHeight=102f;
    public const float StoryBackX=16f, StoryBackY=10f;
    public static void ApplyStoryBackArtwork(Button button)
    {
        var face=button!=null?button.targetGraphic as Image:null;
        if(face==null)return;
        var plate=Resources.Load<Sprite>("RuruArt/UI/Story/Common/C02_BackButton");
        var arrowSprite=Resources.Load<Sprite>("RuruArt/UI/Story/Common/C03_BackArrow");
        if(plate==null||arrowSprite==null)
        {
            Debug.LogError("[BackButton] Missing approved story back artwork.");
            return;
        }
        face.sprite=plate;face.overrideSprite=null;face.type=Image.Type.Simple;
        face.material=null;face.preserveAspect=false;face.color=Color.white;
        face.raycastTarget=true;face.raycastPadding=Vector4.zero;
        if(face.transform!=button.transform && face.transform.parent==button.transform)
        {
            var r=face.rectTransform;
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            r.localScale=Vector3.one;r.localRotation=Quaternion.identity;
        }
        var arrow=button.transform.Find("Arrow")?.GetComponent<Image>();
        if(arrow==null)arrow=Strip(button.transform,"Arrow",.27f,.24f,.73f,.76f,Color.white);
        arrow.sprite=arrowSprite;arrow.overrideSprite=null;arrow.type=Image.Type.Simple;
        arrow.material=null;arrow.color=Color.white;arrow.preserveAspect=true;arrow.raycastTarget=false;
        var rt=arrow.rectTransform;
        rt.anchorMin=new Vector2(.27f,.24f);rt.anchorMax=new Vector2(.73f,.76f);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        rt.localScale=Vector3.one;rt.localRotation=Quaternion.identity;
        arrow.transform.SetAsLastSibling();
        RuruSettingsButtonFeedback.Attach(button);
    }

    // Same fitted 16:9 reference geometry, even when the parent is a full
    // window rather than the story library's fitted stage.
    public static Rect StoryReferenceRect(Vector2 parentSize,Rect pixels)
    {
        if(parentSize.x<=0f||parentSize.y<=0f)return pixels;
        float scale=Mathf.Min(parentSize.x/1920f,parentSize.y/1080f);
        Vector2 origin=(parentSize-new Vector2(1920f,1080f)*scale)*.5f;
        return new Rect(origin+pixels.position*scale,pixels.size*scale);
    }

    public static void StyleActionCaption(TMP_Text label,float maximum,bool wrap=false)
    {
        if(label==null)return;
        var font=Font();
        if(font!=null){label.font=font;label.fontSharedMaterial=font.material;EnsureGlyphs(font,label.text);}
        label.fontStyle=FontStyles.Bold;label.fontWeight=FontWeight.Regular;
        label.alignment=TextAlignmentOptions.Midline;
        label.characterSpacing=0f;label.wordSpacing=0f;label.margin=Vector4.zero;
        label.enableAutoSizing=true;label.fontSizeMin=16f;label.fontSizeMax=maximum;label.fontSize=maximum;
        label.enableWordWrapping=wrap;label.overflowMode=TextOverflowModes.Truncate;label.raycastTarget=false;
    }

    public static readonly Color Ink = new Color32(36, 29, 52, 255);
    public static readonly Color Paper = new Color32(241, 235, 249, 255);
    public static readonly Color Muted = new Color32(191, 180, 211, 255);
    public static readonly Color Lilac = new Color32(192, 172, 229, 255);
    public static readonly Color Mint = new Color32(157, 222, 201, 255);
    public static readonly Color Rose = new Color32(247, 166, 183, 255);
    private static Sprite shell, inset, mainKey, altKey;
    private static Sprite printPrimary, printSecondary, printSongSelection;
    public static Sprite PrintPrimary => printPrimary != null ? printPrimary :
        (printPrimary = Resources.Load<Sprite>("RuruArt/UI/PrintActionPrimary"));
    public static Sprite PrintSecondary => printSecondary != null ? printSecondary :
        (printSecondary = Resources.Load<Sprite>("RuruArt/UI/PrintActionSecondary"));
    public static Sprite PrintSongSelection => printSongSelection != null ? printSongSelection :
        (printSongSelection = Resources.Load<Sprite>("RuruArt/UI/PrintSongSelection"));

    // Visual-only substitution: the existing graphic, hit area, callbacks,
    // text and Selectable color transitions are deliberately preserved.
    public static void ApplyPrintAction(Button button,bool primary)
    {
        var image=button!=null ? button.targetGraphic as Image : null;
        var sprite=primary ? PrintPrimary : PrintSecondary;
        if(image==null||sprite==null)return;
        image.sprite=sprite;
        image.type=Image.Type.Sliced;
        image.color=Color.white;
    }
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
    // Keep the original Paperlogy SDF asset/material and all serialized
    // references. Its source TTF is already embedded and dynamic.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnableKoreanGlyphGrowth()
    {
        PrepareFont(Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme")?.interfaceFont);
        PrepareFont(TMP_Settings.defaultFontAsset);
    }

    private static TMP_FontAsset PrepareFont(TMP_FontAsset font)
    {
        if(font!=null && font.atlasPopulationMode==AtlasPopulationMode.Dynamic)
            font.isMultiAtlasTexturesEnabled=true;
        return font;
    }

    public static bool EnsureGlyphs(TMP_FontAsset font,string value)
    {
        if(font==null||string.IsNullOrEmpty(value))return font!=null;
        PrepareFont(font);
        if(Application.isPlaying) RuruLocale.PrepareFont(font,value);
        // Asking TMP to add missing characters uses the existing embedded TTF.
        // Do not replace Korean characters with similar words or square marks.
        uint[] missing;
        return font.HasCharacters(value,out missing,true,true);
    }

    public static TMP_FontAsset Font(bool display=false)
    {
        var theme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        if(theme!=null)
        {
            var f=theme.interfaceFont; // All visible text uses the approved Paperlogy-7Bold asset.
            if(f!=null) { if(Application.isPlaying) RuruLocale.PrepareFont(f,null); return PrepareFont(f); }
        }
        return PrepareFont(TMP_Settings.defaultFontAsset);
    }
    public static TMP_Text Text(Transform parent,string name,string value,float l,float b,float r,float t,float size,Color color,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft,bool display=false)
    {
        var label=Region(parent,name,l,b,r,t).gameObject.AddComponent<TextMeshProUGUI>();
        label.font=Font(display);
        EnsureGlyphs(label.font,value);
        if(Application.isPlaying) RuruLocale.Bind(label,value); else label.text=value;
        label.color=color; label.alignment=alignment;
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
        RuruMenuMotion.Attach(button);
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
    private static readonly Color Rule = new Color32(118,108,128,255);
    private static readonly Color Lilac = new Color32(192,172,229,255);
    private static readonly Color PanelTint = Color.white;
    private static readonly Color Rose = new Color32(247,166,183,255);
    private static readonly Color HoverPrimary = new Color32(232,216,245,255);
    private static readonly Color HoverSecondary = new Color32(67,59,80,255);
    private static readonly Color PressPrimary = new Color32(190,170,215,255);
    private static readonly Color PressSecondary = new Color32(82,69,97,255);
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
        area.sizeDelta = new Vector2(400f,320f);
        area.anchoredPosition = new Vector2(-86f,0f);
        RuruConsoleUI.Text(area,"PauseHeading","일시정지",92f/400f,252f/320f,344f/400f,296f/320f,34f,Cream).fontSizeMin=28f;
        for(int i=0;i<Names.Length;i++)
        {
            float top=(232f-i*76f)/320f;
            var row=RuruConsoleUI.Region(area,Names[i],32f/400f,top-60f/320f,368f/400f,top);
            var hit=row.gameObject.AddComponent<Image>();
            hit.raycastTarget=true;
            var label=RuruConsoleUI.Text(row,"ButtonText",Labels[i],60f/336f,0f,300f/336f,1f,28f,Cream,TextAlignmentOptions.MidlineLeft);
            label.overflowMode=TextOverflowModes.Overflow;
            label.fontSizeMin=24f;
            row.gameObject.AddComponent<Button>().targetGraphic=label;
        }
        return area;
    }

    public static void Prepare(RectTransform area)
    {
        if(area==null || area.name!="PauseSideMenu")return;
        bool tutorial=area.gameObject.scene.name=="Tutorial";
        EnsureSurface(area);
        if(tutorial)PrepareTutorialPause(area);
        // The old static divider is now replaced by the hovered label's own underline.
        foreach(string name in new[]{"PauseDivider","PauseRhythmLong","PauseRhythmShort","PauseSecondaryDivider"})
        {
            var decoration=area.Find(name);
            if(decoration!=null)decoration.gameObject.SetActive(false);
        }
        RuruDialogueLayout.Space(area.Find("PauseHeading")?.GetComponent<TMP_Text>());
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
            RuruLocale.Bind(label,tutorial?(i==1?"다시 연습":i==2?"튜토리얼 스킵":Labels[i]):Labels[i]);
            label.color=Cream;
            RuruDialogueLayout.Space(label);
            label.alignment=tutorial?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft;
            label.maskable=false;
            label.overflowMode=TextOverflowModes.Overflow;
            label.raycastTarget=false;
            label.canvasRenderer.SetAlpha(1f);
            var hit=row.GetComponent<Image>();
            if(hit!=null)
            {
                hit.enabled=true;
                hit.raycastTarget=true;
                hit.sprite=null;
                hit.type=Image.Type.Simple;
                hit.color=Color.clear;
            }
            // Preserve the authored hit rectangle, but remove the box and C-shaped glyph.
            var oldVisual=row.Find("RowVisual");
            if(oldVisual!=null)oldVisual.gameObject.SetActive(false);
            var oldMark=row.Find("HoverMark");
            if(oldMark!=null)oldMark.gameObject.SetActive(false);
            label.fontStyle &= ~FontStyles.Underline;
            button.targetGraphic=label;
            button.transition=Selectable.Transition.None;
            button.navigation=new Navigation { mode=Navigation.Mode.None };
        }
    }

    private static void PrepareTutorialPause(RectTransform area)
    {
        // Dedicated tutorial menu, with an explicit skip action.
        area.anchorMin=area.anchorMax=new Vector2(.5f,.5f);
        area.pivot=new Vector2(.5f,.5f);
        area.sizeDelta=new Vector2(400f,328f);
        area.anchoredPosition=Vector2.zero;
        var shade=area.parent.Find("PauseEdgeShade");
        if(shade!=null)shade.gameObject.SetActive(false);
        var scrim=area.parent.GetComponent<Image>();
        if(scrim!=null){scrim.sprite=null;scrim.color=new Color(.075f,.055f,.105f,.78f);}
        var heading=area.Find("PauseHeading") as RectTransform;
        if(heading!=null)
        {
            heading.anchorMin=new Vector2(0,.77f);heading.anchorMax=new Vector2(1,1);
            heading.offsetMin=heading.offsetMax=Vector2.zero;
            var label=heading.GetComponent<TMP_Text>();
            if(label!=null){RuruLocale.Bind(label,"일시정지");label.alignment=TextAlignmentOptions.Center;label.fontSize=34;label.fontSizeMax=34;}
        }
        for(int i=0;i<3;i++)
        {
            var row=area.Find(Names[i]) as RectTransform;
            if(row==null)continue;
            float top=.65f-i*.25f;
            row.anchorMin=new Vector2(.12f,top-.19f);row.anchorMax=new Vector2(.84f,top);
            row.offsetMin=row.offsetMax=Vector2.zero;
            var text=row.Find("ButtonText") as RectTransform;
            if(text!=null){text.anchorMin=Vector2.zero;text.anchorMax=Vector2.one;text.offsetMin=text.offsetMax=Vector2.zero;}
        }
    }

    // Visible button art is deliberately smaller than the fixed raycast area.
    private static void EnsureRowVisual(RectTransform row,int index)
    {
        var rt=row.Find("RowVisual") as RectTransform;
        if(rt==null)
        {
            rt=RuruConsoleUI.Region(row,"RowVisual",24f/336f,6f/60f,248f/336f,54f/60f);
            rt.SetAsFirstSibling();
        }
        var image=rt.GetComponent<Image>();
        if(image==null)image=rt.gameObject.AddComponent<Image>();
        image.sprite=RowSprite;
        image.type=Image.Type.Sliced;
        image.raycastTarget=false;
        image.color=Color.clear;
    }

    // Keep a reference 16:9 scale within other aspect ratios without changing
    // GameplayCanvas, chart coordinates or the pause animation's child transforms.
    public static float CalculateFitScale(float width,float height,float canvasScale)
    {
        if(width<=0f||height<=0f||canvasScale<=0f)return 1f;
        return Mathf.Min(1f,Mathf.Min(width/1920f,height/1080f)/canvasScale);
    }

    private static void EnsureSurface(RectTransform area)
    {
        // No floating panel: blend a transparent-to-dark shade into the right screen edge.
        var shade=area.parent.Find("PauseEdgeShade") as RectTransform;
        if(shade==null)
        {
            var old=area.Find("PauseBorder");
            if(old!=null)old.gameObject.SetActive(false);
            var image=RuruConsoleUI.Strip(area.parent,"PauseEdgeShade",1f,0f,1f,1f,Color.white);
            image.sprite=PanelSprite;
            image.type=Image.Type.Simple;
            shade=image.rectTransform;
            shade.pivot=new Vector2(1f,.5f);
            shade.sizeDelta=new Vector2(660f,0f);
            shade.anchoredPosition=Vector2.zero;
            shade.SetAsFirstSibling();
        }
        if(area.Find("PauseDivider")==null)
            RuruConsoleUI.Strip(area,"PauseDivider",92f/400f,244f/320f,270f/400f,245f/320f,Rule).transform.SetSiblingIndex(1);
        if(area.Find("PauseRhythmLong")==null)
            RuruConsoleUI.Strip(area,"PauseRhythmLong",274f/400f,243f/320f,290f/400f,245f/320f,Lilac).transform.SetSiblingIndex(2);
        if(area.Find("PauseRhythmShort")==null)
            RuruConsoleUI.Strip(area,"PauseRhythmShort",294f/400f,243f/320f,300f/400f,245f/320f,Rose).transform.SetSiblingIndex(3);
        var secondary=area.Find("PauseSecondaryDivider");
        if(secondary!=null)secondary.gameObject.SetActive(false);
    }

    // All idle rows have the same color. Highlight only the active pointer.
    public static Color PauseLabelColor(bool hover,bool pressed,bool interactable)
    {
        Color c=pressed?Rose:hover?HoverPrimary:Cream;
        if(!interactable)c.a=.45f;
        return c;
    }

    public static void UpdateFeedback(RectTransform area,bool canClick)
    {
        if(area==null||!area.gameObject.activeInHierarchy)return;
        bool tutorial=area.gameObject.scene.name=="Tutorial";
        var canvas=area.GetComponentInParent<Canvas>();
        if(canvas!=null)
        {
            var root=canvas.rootCanvas;
            var viewport=root.pixelRect;
            float fit=CalculateFitScale(viewport.width,viewport.height,root.scaleFactor);
            area.localScale=new Vector3(fit,fit,1f);
            area.anchoredPosition=tutorial?Vector2.zero:new Vector2(-86f*fit,0f);
            var shade=area.parent.Find("PauseEdgeShade") as RectTransform;
            if(shade!=null)shade.sizeDelta=new Vector2(660f*fit,0f);
        }
        Camera cam=canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
        for(int i=0;i<Names.Length;i++)
        {
            var row=area.Find(Names[i]) as RectTransform;
            if(row==null)continue;
            var label=row.Find("ButtonText")?.GetComponent<TMP_Text>();
            var button=row.GetComponent<Button>();
            if(label==null||button==null)continue;
            bool enabled=button.IsInteractable();
            bool hover=canClick&&enabled&&RectTransformUtility.RectangleContainsScreenPoint(row,Input.mousePosition,cam);
            bool pressed=hover&&Input.GetMouseButton(0);

            // A clicked button can remain EventSystem-selected after the pointer leaves.
            // Only the current pointer target receives hover feedback in this mouse menu.
            Color normal=Cream;
            Color target=PauseLabelColor(hover,pressed,enabled||!canClick);
            label.color=canClick?Color.Lerp(label.color,target,Mathf.Clamp01(Time.unscaledDeltaTime*18f)):normal;
            if(hover)label.fontStyle|=FontStyles.Underline;
            else label.fontStyle&=~FontStyles.Underline;
            // No per-frame label translation or scale: preserve Inspector typography.

        }
    }
}

// Shared visual-novel layout: a single bottom-aligned text surface,
// short typographic actions, and a consistent 16:9 content stage.
public static class RuruDialogueLayout
{
    public const float SecondsPerCharacter = .05f;
    public static readonly Color Cream = new Color32(252,234,226,255);
    public static readonly Color Surface = new Color32(30,25,43,179);

    public static void Space(TMP_Text label)
    {
        if(label==null)return;
        label.characterSpacing=4f;
        label.wordSpacing=12f;
        label.lineSpacing=8f;
    }

    public static RectTransform Build(Transform stage,out TMP_Text speaker,out TMP_Text body)
    {
        var bottom=RuruConsoleUI.Strip(stage,"DialogueBottomDecoration",0,0,1,.16f,Color.white);
        bottom.sprite=Resources.Load<Sprite>("RuruArt/UI/Story/Dialogue/D01_BottomDecoration");
        bottom.raycastTarget=false;bottom.enabled=bottom.sprite!=null;
        var band=RuruConsoleUI.Strip(stage,"DialoguePanel",.025f,.012f,.975f,.294f,Color.white);
        band.sprite=Resources.Load<Sprite>("RuruArt/UI/Story/Dialogue/D02_DialoguePanel");
        band.type=Image.Type.Simple;band.color=band.sprite!=null?Color.white:Surface;
        var panel=band.rectTransform;
        var nameplate=RuruConsoleUI.Strip(panel,"SpeakerNameplate",.065f,.76f,.255f,1.05f,Color.white);
        nameplate.sprite=Resources.Load<Sprite>("RuruArt/UI/Story/Dialogue/D03_Nameplate");
        nameplate.preserveAspect=true;nameplate.raycastTarget=false;
        speaker=RuruConsoleUI.Text(panel,"Speaker","",.081f,.79f,.211f,1.02f,30f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
        body=RuruConsoleUI.Text(panel,"Dialogue","",.085f,.34f,.905f,.75f,36f,RuruConsoleUI.Ink,TextAlignmentOptions.TopLeft);
        body.enableWordWrapping=true;
        body.fontSizeMin=24f;
        body.overflowMode=TextOverflowModes.Overflow;
        speaker.characterSpacing=0f;speaker.wordSpacing=2f;
        body.characterSpacing=0f;body.wordSpacing=3f;body.lineSpacing=5f;
        return panel;
    }

    public static void UpdateSpeakerNameplate(TMP_Text speaker)
    {
        if(speaker==null)return;
        var plate=speaker.transform.parent.Find("SpeakerNameplate");
        if(plate!=null)plate.gameObject.SetActive(speaker.gameObject.activeSelf&&!string.IsNullOrWhiteSpace(speaker.text));
    }

    public static Button Action(Transform panel,string name,string title,float left,float right,UnityAction callback,out TMP_Text label)
    {
        // A compact text action with generous hit area, no permanent filled button.
        var image=RuruConsoleUI.Strip(panel,name,left,.045f,right,.235f,Color.white);
        bool dialogue=panel.name=="DialoguePanel";
        string asset=dialogue?"RuruArt/UI/Story/Dialogue/D05_Utility_Normal":"RuruArt/UI/Setting/02_Action_Normal";
        image.sprite=Resources.Load<Sprite>(asset);image.type=Image.Type.Simple;
        image.raycastTarget=true;
        label=RuruConsoleUI.Text(image.transform,"Caption",title,.06f,0f,.94f,1f,24f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
        label.fontSizeMin=18f;
        label.overflowMode=TextOverflowModes.Overflow;
        Space(label);
        label.characterSpacing=0f;
        label.wordSpacing=2f;
        var button=image.gameObject.AddComponent<Button>();
        button.targetGraphic=image;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        var colors=button.colors;
        colors.normalColor=Color.white;
        colors.highlightedColor=new Color32(220,188,255,255);
        colors.selectedColor=Color.white;
        colors.pressedColor=new Color32(247,166,183,255);
        colors.disabledColor=new Color(.6f,.6f,.6f,.5f);
        colors.fadeDuration=.09f;
        button.colors=colors;
        if(callback!=null)button.onClick.AddListener(callback);
        string shortcut = name == "History" ? "H" : name == "Auto" ? "A" :
            name == "Skip" || name == "CloseHistory" || name == "Cancel" ? "ESC" :
            name == "NextDialogue" || name == "LeaveTutorial" ? "ENTER" :
            name == "RetryTutorial" ? "R" : name == "PracticeSkip" ? "TAB" : null;
        if (shortcut != null) AddShortcutHint(button, label, shortcut);
        if(dialogue&&(name=="NextDialogue"||name=="RetryTutorial"||name=="LeaveTutorial"))
        {
            image.rectTransform.anchorMin=new Vector2(left,.105f);
            image.rectTransform.anchorMax=new Vector2(right,.29f);
            image.rectTransform.offsetMin=image.rectTransform.offsetMax=Vector2.zero;
            var cap=image.transform.Find("ShortcutKey");if(cap!=null)cap.gameObject.SetActive(false);
            label.rectTransform.anchorMin=new Vector2(.16f,.1f);
            label.rectTransform.anchorMax=new Vector2(.88f,.88f);
            label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
            label.alignment=TextAlignmentOptions.Center;
        }
        RuruSettingsButtonFeedback.Attach(button);
        RuruMenuMotion.Attach(button);
        return button;
    }

    // Compact keyboard hints, styled as part of the dialogue typography.
    // The reusable rounded silhouette has no heavy frame or bright bevel.
    private static Sprite shortcutShape;
    private static Sprite ShortcutShape()
    {
        if (shortcutShape != null) return shortcutShape;
        const int size=32;
        const float radius=7f;
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
        tex.name="DialogueShortcutRounded";
        tex.hideFlags=HideFlags.HideAndDontSave;
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.filterMode=FilterMode.Bilinear;
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float dx=Mathf.Max(0f,Mathf.Abs(x+.5f-size*.5f)-(size*.5f-radius));
            float dy=Mathf.Max(0f,Mathf.Abs(y+.5f-size*.5f)-(size*.5f-radius));
            float coverage=Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));
            pixels[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(coverage*255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false,true);
        shortcutShape=Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),
            100f,0,SpriteMeshType.FullRect,new Vector4(8,8,8,8));
        shortcutShape.hideFlags=HideFlags.HideAndDontSave;
        return shortcutShape;
    }

    public static void AddShortcutHint(Button button,TMP_Text label,string key)
    {
        if(button==null||label==null||string.IsNullOrEmpty(key)||
            button.transform.Find("ShortcutKey")!=null)return;
        RectTransform rt=label.rectTransform;
        if(rt.parent!=button.transform)return;

        string shown=key=="ENTER"?"Enter":key=="ESC"?"Esc":key=="TAB"?"Tab":key;
        const float height=32f;
        const float gap=9f;
        const float textSize=21f;
        // Fit the complete key name rather than truncate it with an ellipsis.
        var cap=RuruConsoleUI.Strip(button.transform,"ShortcutKey",.5f,.5f,.5f,.5f,
            new Color32(66,54,87,255));
        cap.sprite=ShortcutShape();
        cap.type=Image.Type.Sliced;
        cap.raycastTarget=false;
        var keyText=RuruConsoleUI.Text(cap.transform,"Key",shown,0f,0f,1f,1f,textSize,
            new Color32(235,223,249,255),TextAlignmentOptions.Center);
        keyText.enableAutoSizing=false;
        keyText.enableWordWrapping=false;
        keyText.overflowMode=TextOverflowModes.Overflow;
        keyText.fontSize=textSize;
        keyText.characterSpacing=0f;
        keyText.wordSpacing=0f;
        keyText.margin=Vector4.zero;
        keyText.raycastTarget=false;
        float minimum=key=="ENTER"?86f:key.Length==3?58f:36f;
        float keyWidth=Mathf.Max(minimum,Mathf.Ceil(keyText.GetPreferredValues(shown).x+18f));
        // The caption uses the remaining real button width, not a Korean-only
        // fixed width. Reserve a separate right-aligned area for the shortcut.
        rt.anchorMin=Vector2.zero;
        rt.anchorMax=Vector2.one;
        rt.pivot=new Vector2(.5f,.5f);
        rt.offsetMin=new Vector2(6f,0f);
        rt.offsetMax=new Vector2(-(keyWidth+gap+6f),0f);
        label.characterSpacing=0f;
        label.wordSpacing=2f;
        label.fontSizeMin=18f;
        label.enableWordWrapping=false;
        label.overflowMode=TextOverflowModes.Overflow;
        label.alignment=TextAlignmentOptions.MidlineRight;
        var cr=cap.rectTransform;
        cr.anchorMin=cr.anchorMax=new Vector2(1f,.5f);
        cr.pivot=new Vector2(1f,.5f);
        cr.sizeDelta=new Vector2(keyWidth,height);
        cr.anchoredPosition=new Vector2(-6f,0f);
        keyText.rectTransform.offsetMin=new Vector2(6f,0f);
        keyText.rectTransform.offsetMax=new Vector2(-6f,0f);
    }

    public static Sprite StoryBackground(StoryLine line, Sprite defaultBackground)
    {
        if(line!=null && line.background!=null)return line.background;
        if(defaultBackground!=null)return defaultBackground;
        if(line==null)return null;
        // Independent perspectives; future episode-specific artwork still overrides these defaults.
        if(line.speaker=="루루" && line.hideRight && !line.hideLeft)
            return LoadStoryBackdrop("Story_Lulu");
        if(line.speaker=="피노" && line.hideLeft && !line.hideRight)
            return LoadStoryBackdrop("Story_Pino");
        return null;
    }

    private static readonly System.Collections.Generic.Dictionary<string,Sprite> backdropCache = new System.Collections.Generic.Dictionary<string,Sprite>();
    private static readonly System.Collections.Generic.HashSet<string> warnedBackdrop = new System.Collections.Generic.HashSet<string>();
    public static Sprite LoadStoryBackdrop(string name)
    {
        if(backdropCache.TryGetValue(name,out var cached)&&cached!=null)return cached;
        string path="RuruArt/Story/"+name;
        Sprite sprite=Resources.Load<Sprite>(path);
        if(sprite==null)
        {
            var texture=Resources.Load<Texture2D>(path);
            if(texture!=null)
            {
                // Also accepts ordinary Default textures and multiple-sprite imports.
                sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100f);
                sprite.name=name+"_Full";
                sprite.hideFlags=HideFlags.DontSave;
            }
        }
        if(sprite==null)
        {
            var sprites=Resources.LoadAll<Sprite>(path);
            if(sprites.Length>0)sprite=sprites[0];
        }
        if(sprite!=null)backdropCache[name]=sprite;
        else if(warnedBackdrop.Add(name))Debug.LogWarning("[Story] Missing background: Assets/Resources/"+path+".png. Use the Story background check in Tools/Lulu In Beat/스토리.");
        return sprite;
    }

    public static void ShowStoryBackdrop(Image image, Sprite sprite, bool showFallback)
    {
        if(image==null)return;
        image.overrideSprite=null;
        image.sprite=sprite;
        image.type=Image.Type.Simple;
        image.material=null;
        image.color=sprite!=null?Color.white:RuruConsoleUI.Ink;
        image.preserveAspect=true;
        image.canvasRenderer.SetAlpha(1f);
        image.enabled=sprite!=null||showFallback;
        image.raycastTarget=false;
    }

    public static void PlaceStoryPortraits(Image lulu, Image pino, StoryLine line)
    {
        // Restore both defaults first so previous solo placements never leak into later cuts.
        PlacePortrait(lulu,.055f,.475f);
        PlacePortrait(pino,.525f,.945f);
        if(line!=null && line.hideLeft!=line.hideRight)
        {
            Image solo=line.hideLeft?pino:lulu;
            var placement=line.portraitPlacement;
            if(placement==StoryPortraitPlacement.Automatic)
                placement=line.hideLeft?StoryPortraitPlacement.Left:StoryPortraitPlacement.Right;
            switch(placement)
            {
                case StoryPortraitPlacement.Left: PlacePortrait(solo,.045f,.495f);break;
                case StoryPortraitPlacement.Center: PlacePortrait(solo,.275f,.725f);break;
                case StoryPortraitPlacement.Right: PlacePortrait(solo,.505f,.955f);break;
            }
        }
        AlignPinoPortrait(pino);
    }
    // Reference pixels converted using the 0.66-height portrait stage.
    public const float StoryPortraitLiftPixels=70f;
    private static void PlacePortrait(Image actor,float left,float right)
    {
        if(actor==null)return;
        var rt=actor.rectTransform;
        // Keep the existing crop size; translate the registration upward.
        const float portraitScale=.92f;
        const float centerY=.26f*.8f-.135f+StoryPortraitLiftPixels/(1080f*.66f);
        float center=(left+right)*.5f;
        float halfWidth=(right-left)*.5f*portraitScale;
        float halfHeight=.74f*portraitScale;
        rt.anchorMin=new Vector2(center-halfWidth,centerY-halfHeight);
        rt.anchorMax=new Vector2(center+halfWidth,centerY+halfHeight);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        actor.preserveAspect=true;
    }

    // Registration landmarks estimated from the actual five 1086x1448
    // original portraits (top-left image coordinates). Use crown-to-chin
    // height and midpoint of both eyes, NOT wing/arm/silhouette bounds.
    // The basic portrait (index 1) retains the original camera framing.
    private static readonly Vector3[] PinoFaceLandmarks =
    {
        new Vector3(551f,477f,411f), // 고민
        new Vector3(560f,444f,377f), // 기본
        new Vector3(557f,475f,405f), // 당당
        new Vector3(551f,447f,381f), // 소개
        new Vector3(548f,454f,388f)  // 의문
    };

    // Equal face size and eye anchor within the enlarged 112px profile mask.
    public static Vector4 PinoProfilePlacement(int expression,Vector2 art)
    {
        var point=PinoFaceLandmarks[Mathf.Clamp(expression,0,PinoFaceLandmarks.Length-1)];
        if(art.x<=0f||art.y<=0f)return Vector4.zero;
        float scale=84f/point.z;
        Vector2 size=art*(1448f/art.y)*scale;
        return new Vector4(size.x,size.y,
            -((point.x/1086f)-.5f)*size.x,
            ((point.y/1448f)-.5f)*size.y-6.5f);
    }

    private static Vector2 FitPortrait(Vector2 slot,Vector2 art)
    {
        if(slot.x<=0f||slot.y<=0f||art.x<=0f||art.y<=0f)return Vector2.zero;
        return art*Mathf.Min(slot.x/art.x,slot.y/art.y);
    }

    // x = uniform scale; y/z = position offset in the parent canvas units.
    // Keep independent portrait registration from actual character height.
    public static Vector3 PinoPortraitRegistration(int expression,Vector2 slot,Vector2 referenceArt,Vector2 currentArt)
    {
        if(expression<0||expression>=PinoFaceLandmarks.Length||expression==1)return new Vector3(1f,0f,0f);
        var a=FitPortrait(slot,referenceArt);
        var b=FitPortrait(slot,currentArt);
        if(a.y<=0f||b.y<=0f)return new Vector3(1f,0f,0f);
        var target=PinoFaceLandmarks[1];
        var source=PinoFaceLandmarks[expression];
        float scale=(a.y*target.z)/(b.y*source.z);
        var targetEye=new Vector2((target.x/1086f-.5f)*a.x,(.5f-target.y/1448f)*a.y);
        var sourceEye=new Vector2((source.x/1086f-.5f)*b.x,(.5f-source.y/1448f)*b.y);
        var offset=targetEye-sourceEye*scale;
        return new Vector3(scale,offset.x,offset.y);
    }

    private static void AlignPinoPortrait(Image actor)
    {
        if(actor==null)return;
        var rt=actor.rectTransform;
        rt.localScale=Vector3.one;
        if(actor.sprite==null)return;
        var theme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        var portraits=theme!=null?theme.pinoDialoguePortraits:null;
        if(portraits==null||portraits.Length<5||portraits[1]==null)return;
        int expression=System.Array.IndexOf(portraits,actor.sprite);
        if(expression<0||expression>=PinoFaceLandmarks.Length||expression==1)return;
        rt.ForceUpdateRectTransforms();
        var correction=PinoPortraitRegistration(expression,rt.rect.size,portraits[1].rect.size,actor.sprite.rect.size);
        rt.localScale=new Vector3(correction.x,correction.x,1f);
        rt.anchoredPosition+=new Vector2(correction.y,correction.z);
    }

    public static RectTransform PortraitStage(Transform stage)
    {
        var actors=RuruConsoleUI.Region(stage,"PortraitClip",.055f,.25f,.945f,.91f);
        // This is a registration rectangle, not a clipping boundary.
        // Portraits extend behind the independently translucent dialogue band.
        return actors;
    }
}

// Per-surface input gate. Chart input never calls it.
public sealed class RuruMenuInputGate
{
    private float nextTime = float.NegativeInfinity;
    private int lastFrame = -1;
    public bool IsLocked(float now, int frame) => frame == lastFrame || now < nextTime;
    public bool TryAccept(float now, int frame, float cooldown)
    {
        if (IsLocked(now, frame)) return false;
        lastFrame = frame;
        nextTime = now + Mathf.Max(0f, cooldown);
        return true;
    }
    public bool TryAccept(float cooldown = .18f) => TryAccept(Time.unscaledTime, Time.frameCount, cooldown);
    public bool Locked => IsLocked(Time.unscaledTime, Time.frameCount);
}

// Shared controls used by both story and tutorial. No gameplay objects are touched.
public sealed class RuruDialogueTools
{
    private readonly System.Collections.Generic.List<string> history = new System.Collections.Generic.List<string>();
    private readonly Image mask;
    private readonly GameObject log, skipConfirm;
    private readonly CanvasGroup dialogueGroup;
    private float dialogueBeforeModalAlpha;
    private bool dialogueBeforeModalInteractable, dialogueBeforeModalRaycasts, dialogueHiddenForModal;
    private const float HistoryOpacity=.82f;
    private readonly UnityAction skipTutorial;
    private readonly Button[] confirmButtons;
    private int confirmIndex;
    private readonly TMP_Text logText, autoLabel;
    private readonly Button skipButton;
    private readonly UnityAction advance, skip;
    private bool automatic, fading;
    private float readyTime;
    private readonly RuruMenuInputGate inputGate = new RuruMenuInputGate();
    public bool InputLocked => inputGate.Locked;
    public bool TryAcceptAction(float cooldown = .18f) => inputGate.TryAccept(cooldown);
    public bool Busy => fading || log.activeSelf || skipConfirm.activeSelf;
    public RuruDialogueTools(RectTransform panel, UnityAction next, UnityAction skip, UnityAction skipTutorial=null)
    {
        advance=next;
        this.skip=skip;
        this.skipTutorial=skipTutorial;
        dialogueGroup=panel.GetComponent<CanvasGroup>();
        if(dialogueGroup==null)dialogueGroup=panel.gameObject.AddComponent<CanvasGroup>();
        // Dialogue art is unobstructed above the bottom panel. Keep utility
        // controls inside the bottom panel, separate from the speech area.
        var auto=RuruDialogueLayout.Action(panel,"Auto","자동",.17f,.26f,ToggleAuto,out autoLabel);
        skipButton=RuruDialogueLayout.Action(panel,"Skip","스킵",.27f,.36f,OpenSkipConfirm,out var skipLabel);
        var historyButton=RuruDialogueLayout.Action(panel,"History","기록",.075f,.16f,OpenLog,out var historyLabel);
        PositionTool(auto,autoLabel,panel,.075f,"D06_AutoIcon");
        PositionTool(skipButton,skipLabel,panel,.178f,"D07_SkipIcon");
        PositionTool(historyButton,historyLabel,panel,.281f,"D08_LogIcon");
        Transform stage=panel.parent;
        var bg=RuruConsoleUI.Strip(stage,"DialogueHistory",0,0,1,1,new Color(.075f,.055f,.105f,HistoryOpacity));
        bg.raycastTarget=true;
        log=bg.gameObject;
        var title=RuruConsoleUI.Text(bg.transform,"HistoryTitle","대화 기록",.08f,.86f,.78f,.96f,32f,RuruDialogueLayout.Cream,TextAlignmentOptions.MidlineLeft);
        var close=RuruDialogueLayout.Action(bg.transform,"CloseHistory","닫기",.81f,.93f,CloseLog,out var closeLabel);
        // Full-screen history must not inherit the dialogue-relative 19% height.
        SetToolbarRect((RectTransform)close.transform,.815f,.078f,.935f,.138f);
        ((Image)close.targetGraphic).preserveAspect=true;
        var closeKey=close.transform.Find("ShortcutKey");if(closeKey!=null)closeKey.gameObject.SetActive(false);
        SetToolbarRect(closeLabel.rectTransform,.12f,.13f,.83f,.87f);
        closeLabel.alignment=TextAlignmentOptions.Center;
        // Keep controls at the bottom; use a masked scrollable viewport for long stories.
        var viewport=RuruConsoleUI.Region(bg.transform,"HistoryViewport",.085f,.25f,.915f,.84f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();
        var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
        var content=RuruConsoleUI.Region(viewport,"HistoryContent",0,1,1,1);
        content.pivot=new Vector2(.5f,1f);
        logText=RuruConsoleUI.Text(content,"Lines","",0,0,1,1,26f,RuruDialogueLayout.Cream,TextAlignmentOptions.TopLeft);
        logText.enableAutoSizing=false;logText.enableWordWrapping=true;logText.overflowMode=TextOverflowModes.Overflow;
        RuruDialogueLayout.Space(logText);
        scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;
        log.SetActive(false);
        var confirm=RuruConsoleUI.Strip(stage,"StorySkipConfirm",0,0,1,1,new Color(.075f,.055f,.105f,.86f));
        confirm.raycastTarget=true;
        skipConfirm=confirm.gameObject;
        var prompt=RuruConsoleUI.Region(confirm.transform,"Prompt",.16f,.25f,.84f,.77f);
        var confirmArt=prompt.gameObject.AddComponent<Image>();
        confirmArt.sprite=RuruSettingsPopLayout.Asset("01_ConfirmPanel");
        confirmArt.color=Color.white;confirmArt.type=Image.Type.Simple;confirmArt.raycastTarget=false;
        RuruConsoleUI.Text(prompt,"Question","스토리를 건너뛸까요?",.08f,.56f,.92f,.78f,36f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
        var detail=RuruConsoleUI.Text(prompt,"Description",skipTutorial!=null?"스토리만 건너뛰거나 실습까지 생략할 수 있습니다.":"현재 스토리를 건너뜁니다.",.08f,.31f,.92f,.56f,24f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
        detail.enableWordWrapping=true;
        var current=RuruDialogueLayout.Action(prompt,"SkipCurrent","스토리 스킵",.03f,skipTutorial!=null?.31f:.48f,()=>ConfirmSkip(false),out _);
        var all=skipTutorial!=null?RuruDialogueLayout.Action(prompt,"SkipTutorial","전체 튜토리얼 스킵",.33f,.69f,()=>ConfirmSkip(true),out _):null;
        var cancel=RuruDialogueLayout.Action(prompt,"Cancel","취소",skipTutorial!=null?.71f:.52f,.97f,CloseSkipConfirm,out _);
        confirmButtons=all!=null?new[]{current,all,cancel}:new[]{current,cancel};
        // The previous two-button version was ~418 reference pixels wide
        // per button. Use compact 282px / 256px actions instead.
        float width=all!=null?.196f:.216f;
        float height=width*(.68f*1920f)/(.52f*1080f)*136f/488f;
        for(int i=0;i<confirmButtons.Length;i++)
        {
            var button=confirmButtons[i];
            float center=all!=null?.20f+.30f*i:.31f+.38f*i;
            SetToolbarRect((RectTransform)button.transform,center-width*.5f,.16f,center+width*.5f,.16f+height);
            ((Image)button.targetGraphic).preserveAspect=true;
            var shortcut=button.transform.Find("ShortcutKey");if(shortcut!=null)shortcut.gameObject.SetActive(false);
            var caption=button.GetComponentInChildren<TMP_Text>();
            SetToolbarRect(caption.rectTransform,.12f,.12f,.84f,.88f);
            RuruConsoleUI.StyleActionCaption(caption,28f,true);
        }
        skipConfirm.SetActive(false);
        mask=RuruConsoleUI.Strip(stage,"StoryCutMask",0,0,1,1,Color.clear);
        mask.raycastTarget=false;mask.gameObject.SetActive(false);
    }
    private static void SetToolbarRect(RectTransform rt,float l,float b,float r,float t)
    {
        rt.anchorMin=new Vector2(l,b);rt.anchorMax=new Vector2(r,t);
        rt.offsetMin=rt.offsetMax=Vector2.zero;rt.localScale=Vector3.one;
    }
    private static void PositionTool(Button button,TMP_Text label,RectTransform chrome,float left,string iconName)
    {
        button.transform.SetParent(chrome,false);
        SetToolbarRect((RectTransform)button.transform,left,.105f,left+.092f,.29f);
        var shortcut=button.transform.Find("ShortcutKey");
        if(shortcut!=null)shortcut.gameObject.SetActive(false);
        SetToolbarRect(label.rectTransform,.30f,.10f,.87f,.87f);
        label.alignment=TextAlignmentOptions.Center;
        label.fontSizeMin=18f;label.fontSizeMax=25f;
        label.characterSpacing=0;label.wordSpacing=0;
        var icon=RuruConsoleUI.Strip(button.transform,"ToolIcon",.11f,.23f,.27f,.73f,Color.white);
        icon.sprite=Resources.Load<Sprite>("RuruArt/UI/Story/Dialogue/"+iconName);
        icon.preserveAspect=true;icon.raycastTarget=false;
    }

    private void UpdateAuto(){RuruLocale.Bind(autoLabel,automatic?"자동 ON":"자동");RuruSettingsButtonFeedback.SetKeyboardSelected(autoLabel.GetComponentInParent<Button>(),automatic);}
    private void ToggleAuto(){if(Busy||!TryAcceptAction(.22f))return;automatic=!automatic;readyTime=0;UpdateAuto();}
    public void SetSkipAllowed(bool allowed){skipButton.gameObject.SetActive(allowed);}
    public void BeginHistorySection()
    {
        history.Clear();
        logText.text=string.Empty;
        readyTime=0f;
    }

    public void Record(string speaker,string text)
    {
        if(!string.IsNullOrWhiteSpace(text))history.Add((speaker??"")+"    "+text);
        readyTime=0;
    }
    private void HideDialogueForModal()
    {
        if(dialogueHiddenForModal)return;
        dialogueBeforeModalAlpha=dialogueGroup.alpha;
        dialogueBeforeModalInteractable=dialogueGroup.interactable;
        dialogueBeforeModalRaycasts=dialogueGroup.blocksRaycasts;
        dialogueHiddenForModal=true;
        dialogueGroup.alpha=0f;
        dialogueGroup.interactable=false;
        dialogueGroup.blocksRaycasts=false;
    }

    private void RestoreDialogueAfterModal()
    {
        if(!dialogueHiddenForModal)return;
        dialogueHiddenForModal=false;
        dialogueGroup.alpha=dialogueBeforeModalAlpha;
        dialogueGroup.interactable=dialogueBeforeModalInteractable;
        dialogueGroup.blocksRaycasts=dialogueBeforeModalRaycasts;
    }

    private void OpenSkipConfirm()
    {
        if(Busy||!skipButton.gameObject.activeInHierarchy||!skipButton.interactable||!TryAcceptAction(.25f))return;
        readyTime=0;
        HideDialogueForModal();
        RuruMenuFade.Open(skipConfirm);
        skipConfirm.transform.SetAsLastSibling();
        confirmIndex=confirmButtons.Length-1;
        ShowKeyboardChoice(confirmButtons,confirmIndex);
    }
    private void CloseSkipConfirm()
    {
        if (!skipConfirm.activeSelf || RuruMenuFade.IsClosing(skipConfirm) || !TryAcceptAction(.25f)) return;
        RuruMenuFade.Close(skipConfirm,()=>{RestoreDialogueAfterModal();readyTime=0f;});
    }
    private void HideSkipConfirm()
    {
        skipConfirm.SetActive(false);
        RestoreDialogueAfterModal();
        readyTime=0;
    }
    private void ConfirmSkip(bool all)
    {
        if(!skipConfirm.activeSelf||RuruMenuFade.IsClosing(skipConfirm)||!TryAcceptAction(.25f))return;
        HideSkipConfirm();
        StopAuto();
        if(all)skipTutorial?.Invoke();else skip?.Invoke();
    }
    public static bool SubmitPressed()=>Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||Input.GetKeyDown(KeyCode.Space);
    public static void ShowKeyboardChoice(Button[] buttons,int selected)
    {
        for(int i=0;i<buttons.Length;i++)
        {
            var label=buttons[i]!=null?buttons[i].GetComponentInChildren<TMP_Text>(true):null;
            if(label==null)continue;
            RuruMenuMotion.KeyboardChoice(buttons[i],i==selected);
            RuruSettingsButtonFeedback.SetKeyboardSelected(buttons[i],i==selected);
            if(i==selected)label.fontStyle|=FontStyles.Underline;
            else label.fontStyle&=~FontStyles.Underline;
        }
    }
    public static bool NavigateButtons(Button[] buttons,ref int selected)
    {
        if(buttons==null||buttons.Length==0)return false;
        int step=(Input.GetKeyDown(KeyCode.RightArrow)||Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.Tab))?1:
            (Input.GetKeyDown(KeyCode.LeftArrow)||Input.GetKeyDown(KeyCode.UpArrow))?-1:0;
        if(step!=0){selected=(selected+step+buttons.Length)%buttons.Length;ShowKeyboardChoice(buttons,selected);return true;}
        if(SubmitPressed()&&selected>=0&&selected<buttons.Length&&buttons[selected]!=null&&buttons[selected].isActiveAndEnabled&&buttons[selected].IsInteractable())
        {buttons[selected].onClick.Invoke();return true;}
        return false;
    }
    public void HandleEscape(bool visible)
    {
        if(!visible||!Application.isFocused||fading||InputLocked||SceneLoadingTransition.IsLoading)return;
        if(skipConfirm.activeSelf)
        {
            if(Input.GetKeyDown(KeyCode.Escape))CloseSkipConfirm();
            else NavigateButtons(confirmButtons,ref confirmIndex);
            return;
        }
        if(log.activeSelf)
        {
            if(Input.GetKeyDown(KeyCode.Escape)||SubmitPressed())CloseLog();
            else
            {
                var scroll=log.GetComponentInChildren<ScrollRect>();
                if(scroll!=null)
                {
                    if(Input.GetKeyDown(KeyCode.UpArrow))scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+.12f);
                    if(Input.GetKeyDown(KeyCode.DownArrow))scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition-.12f);
                }
            }
            return;
        }
        if(Input.GetKeyDown(KeyCode.Escape)){OpenSkipConfirm();return;}
        if(Input.GetKeyDown(KeyCode.H)){OpenLog();return;}
        if(Input.GetKeyDown(KeyCode.A)){ToggleAuto();return;}
        if(SubmitPressed())advance?.Invoke();
    }

    private void CloseLog()
    {
        if(!log.activeSelf||RuruMenuFade.IsClosing(log)||!TryAcceptAction(.25f))return;
        RuruMenuFade.Close(log,()=>{RestoreDialogueAfterModal();readyTime=0f;});
    }
    private void OpenLog()
    {
        if(Busy||!TryAcceptAction(.25f))return;
        logText.text=string.Join("\n\n",history);
        HideDialogueForModal();
        RuruMenuFade.Open(log);log.transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();
        var rect=logText.rectTransform.parent as RectTransform;
        rect.sizeDelta=new Vector2(0,Mathf.Max(1,logText.GetPreferredValues(logText.text,Mathf.Max(1,rect.rect.width),0).y+20));
        var scroll=rect.parent.GetComponent<ScrollRect>();
        Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;
        readyTime=0;
    }
    public void Tick(bool visible,bool lineComplete,bool canAdvance)
    {
        if(!visible||!automatic||Busy||InputLocked||!lineComplete||!canAdvance||!Application.isFocused){readyTime=0;return;}
        readyTime+=Time.unscaledDeltaTime;
        if(readyTime>=1.1f){readyTime=0;advance();}
    }
    public void StopAuto(){automatic=false;readyTime=0;UpdateAuto();}
    public System.Collections.IEnumerator Cut(System.Action swap,bool reveal=true)
    {
        if(Busy)yield break;
        fading=true;
        mask.gameObject.SetActive(true);mask.transform.SetAsLastSibling();mask.raycastTarget=true;
        for(float t=0;t<.16f;t+=Time.unscaledDeltaTime){mask.color=new Color(.075f,.055f,.105f,Mathf.Clamp01(t/.16f));yield return null;}
        mask.color=new Color(.075f,.055f,.105f,1f);
        swap();
        if(!reveal){mask.color=Color.clear;mask.raycastTarget=false;mask.gameObject.SetActive(false);fading=false;yield break;}
        for(float t=0;t<.20f;t+=Time.unscaledDeltaTime){mask.color=new Color(.075f,.055f,.105f,1-Mathf.Clamp01(t/.20f));yield return null;}
        mask.color=Color.clear;mask.raycastTarget=false;mask.gameObject.SetActive(false);fading=false;
    }
}
