using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// The library is a separate surface inside the already registered StoryScene.
// The dialogue canvas and artwork remain intact beneath its opaque layer.
public sealed class RuruStoryLibraryUI
{
    private readonly GameObject root;
    private readonly Action<StoryEpisode> play;
    private readonly Action close;
    private readonly List<StoryEpisode> episodes = new List<StoryEpisode>();
    private readonly Button[] rows = new Button[6];
    private readonly TMP_Text[] numbers = new TMP_Text[6], titles = new TMP_Text[6], states = new TMP_Text[6];
    private readonly Image[] accents = new Image[6], icons = new Image[6];
    private readonly TMP_Text count, pageText, detailTitle, detailCondition, synopsis, duration, readCaption;
    private readonly Image cover;
    private readonly Button previous, next, readButton;
    private int selected, page, clears;
    private SaveManager.SaveData data;
    private readonly RuruMenuInputGate gate = new RuruMenuInputGate();
    private const int PageSize = 6;
    private static readonly Color32 Ink=new Color32(48,26,70,255);
    private static readonly Color32 Paper=new Color32(253,244,242,255);
    private static readonly Color32 Locked=new Color32(75,60,95,255);
    private const string ArtRoot="RuruArt/UI/Story/";

    // Locked rows remain inspectable without exposing their contents.
    public static string EpisodeRowAsset(bool unlocked,bool complete,bool selected)
        => "L04_Row_"+(!unlocked?"Locked":selected?"Selected":complete?"Read":"Normal");
    // Preserve original row art and alpha, strengthen the two unselected
    // progress colours only. Selected/hover/locked artwork remains intact.
    public static Color32 EpisodeRowTint(string spriteName)
    {
        if(spriteName=="L04_Row_Read")return new Color32(204,241,222,255);
        if(spriteName=="L04_Row_Normal")return new Color32(225,202,246,255);
        return new Color32(255,255,255,255);
    }
    public static Color32 EpisodeStateColor(bool unlocked,bool complete)
        => !unlocked?Locked:complete?new Color32(15,61,45,255):new Color32(89,30,63,255);
    public static Color32 EpisodeTitleColor(bool unlocked)=>unlocked?Ink:Locked;
    public static Color32 EpisodeNumberColor(bool unlocked)=>unlocked?Ink:Locked;
    public bool Visible => root.activeSelf;

    public RuruStoryLibraryUI(Transform canvas, Action<StoryEpisode> play, Action close)
    {
        this.play=play; this.close=close;
        var layer=RuruConsoleUI.Strip(canvas,"StoryLibrarySurface",0,0,1,1,Ink);
        root=layer.gameObject;layer.raycastTarget=true;
        var stage=RuruConsoleUI.Stage(layer.transform,"LibraryStage");
        // Use the exact user-authored PNG layers at their native reference sizes.
        Art(stage,"LibraryBackground","Library/L01_Background",0,0,1920,1080);
        Art(stage,"LibraryHeader","Common/C01_Header",0,0,1920,222);
        Art(stage,"OuterPanel","Library/L02_OuterPanel",72,116,1804,910);
        Art(stage,"DetailPanel","Library/L03_DetailPanel",736,145,1131,854);
        var back=ArtButton(stage,"Back","Common/C02_BackButton",RuruConsoleUI.StoryBackX,RuruConsoleUI.StoryBackY,RuruConsoleUI.StoryBackWidth,RuruConsoleUI.StoryBackHeight,Close);
        RuruConsoleUI.ApplyStoryBackArtwork(back);
        Label(stage,"Heading","스토리",208,8,530,82,46,Paper);
        count=Label(stage,"Progress","",850,151,960,38,24,Ink,TextAlignmentOptions.MidlineRight);
        for(int i=0;i<PageSize;i++)
        {
            int slot=i;float top=199+116*i;
            var image=Art(stage,"Episode_"+(i+1),"Library/L04_Row_Normal",120,top,595,105);
            image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();rows[i]=button;
            button.targetGraphic=image;button.navigation=new Navigation{mode=Navigation.Mode.None};
            button.onClick.AddListener(()=>SelectSlot(slot));
            RuruSettingsButtonFeedback.Attach(button);
            // Native 63x61 selection arrow is outside the row's text area.
            accents[i]=Art(stage,"SelectionArrow_"+i,"Library/L05_SelectArrow",92,top+22,63,61);
            accents[i].enabled=false;
            icons[i]=ChildArt(image.transform,"StatusIcon","Library/L06_BookIcon",.08f,.20f,.21f,.80f);
            ChildArt(image.transform,"Separator","Library/L08_RowSeparator",.25f,.23f,.282f,.77f);
            numbers[i]=RuruConsoleUI.Text(image.transform,"Number","",.30f,.22f,.385f,.82f,24,Ink,TextAlignmentOptions.Center);
            titles[i]=RuruConsoleUI.Text(image.transform,"Title","",.40f,.39f,.96f,.89f,30,Ink);
            titles[i].fontSizeMin=21;titles[i].enableWordWrapping=false;
            states[i]=RuruConsoleUI.Text(image.transform,"State","",.40f,.095f,.83f,.38f,20,Ink);
            states[i].fontSizeMin=16;
        }
        // The authored panel openings are rectangular, but L09 has clipped
        // corners. Restore paper behind those corners before masking the image.
        // The RGB value is sampled from the original L03 PNG, not a new palette.
        var paper=RuruConsoleUI.Strip(stage,"PreviewCornerBacking",0,0,1,1,new Color32(255,246,246,255));
        Pixels(paper.rectTransform,771,202,1049,434);

        // Use the same reference rectangle for the visible frame and its mask.
        // The mask runs through the frame stroke, eliminating both gaps and
        // square-corner bleed without changing the original artwork or layout.
        var clip=RuruConsoleUI.Region(stage,"PreviewSilhouette",0,0,1,1);
        Pixels(clip,764,195,RuruStoryPreviewMask.ReferenceWidth,RuruStoryPreviewMask.ReferenceHeight);
        var shape=clip.gameObject.AddComponent<RuruStoryPreviewMask>();
        shape.color=Color.white;shape.raycastTarget=false;
        clip.gameObject.AddComponent<Mask>().showMaskGraphic=false;
        var preview=RuruConsoleUI.Strip(clip,"PreviewViewport",0,0,1,1,Ink);
        // Keep the original crop center and aspect-fit policy. Slight overscan
        // reaches underneath the stroke; the stencil alone clips the corners.
        preview.rectTransform.anchorMin=new Vector2(4f/1063f,4f/448f);
        preview.rectTransform.anchorMax=new Vector2(1059f/1063f,444f/448f);
        preview.rectTransform.offsetMin=preview.rectTransform.offsetMax=Vector2.zero;
        cover=RuruConsoleUI.Strip(preview.transform,"Artwork",0,0,1,1,Color.white);
        cover.preserveAspect=false;
        var fit=cover.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=16f/9f;
        Art(stage,"PreviewFrame","Library/L09_PreviewFrame",764,195,RuruStoryPreviewMask.ReferenceWidth,RuruStoryPreviewMask.ReferenceHeight);
        Art(stage,"DetailAccent","Library/L10_DetailAccent",764,684,78,63);
        Label(stage,"DetailHeading","상세 정보",850,688,620,58,32,Ink);
        Art(stage,"DetailDivider","Library/L11_DetailDivider",770,760,1054,6);
        detailTitle=Label(stage,"EpisodeTitle","",785,775,1010,49,36,Ink);
        detailTitle.fontSizeMin=23;
        detailCondition=Label(stage,"Condition","",785,829,1010,37,23,Locked);
        synopsis=Label(stage,"Synopsis","",785,871,535,95,25,Ink,TextAlignmentOptions.TopLeft);
        synopsis.fontSizeMin=19;synopsis.enableWordWrapping=true;
        synopsis.overflowMode=TextOverflowModes.Overflow;
        duration=Label(stage,"Meta","",785,971,535,25,19,Locked);
        readButton=ArtButton(stage,"Read","Common/C04_Action_Normal",1422,861,392,94.62f,Read);
        readCaption=RuruConsoleUI.Text(readButton.transform,"Caption","감상하기",.12f,.15f,.77f,.86f,33,Ink,TextAlignmentOptions.Center);
        readCaption.fontSizeMin=22;
        ChildArt(readButton.transform,"PlayArrow","Common/C05_PlayArrow",.80f,.25f,.91f,.76f);
        previous=ArtButton(stage,"Previous","Library/L12_Page_Prev",218,909,105,61,()=>ChangePage(-1));
        next=ArtButton(stage,"Next","Library/L12_Page_Next",518,909,105,61,()=>ChangePage(1));
        ChildArt(previous.transform,"Arrow","Library/L13_PageArrowLeft",.36f,.23f,.63f,.77f);
        ChildArt(next.transform,"Arrow","Library/L14_PageArrowRight",.36f,.23f,.63f,.77f);
        pageText=Label(stage,"Page","",335,909,170,61,25,Ink,TextAlignmentOptions.Center);
    }

    private static void Pixels(RectTransform rt,float x,float y,float w,float h)
    {
        rt.anchorMin=new Vector2(x/1920f,1-(y+h)/1080f);
        rt.anchorMax=new Vector2((x+w)/1920f,1-y/1080f);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
    }
    private static Sprite LoadArt(string path)=>Resources.Load<Sprite>(ArtRoot+path);
    private static Image Art(Transform parent,string name,string path,float x,float y,float w,float h)
    {
        var im=RuruConsoleUI.Strip(parent,name,0,0,1,1,Color.white);
        Pixels(im.rectTransform,x,y,w,h);
        im.sprite=LoadArt(path);im.type=Image.Type.Simple;im.raycastTarget=false;
        im.enabled=im.sprite!=null;
        if(im.sprite==null)Debug.LogError("Missing story UI sprite: "+path);
        return im;
    }
    private static Image ChildArt(Transform parent,string name,string path,float l,float b,float r,float t)
    {
        var im=RuruConsoleUI.Strip(parent,name,l,b,r,t,Color.white);
        im.sprite=LoadArt(path);im.type=Image.Type.Simple;im.preserveAspect=true;
        im.raycastTarget=false;return im;
    }
    private static Button ArtButton(Transform parent,string name,string path,float x,float y,float w,float h,Action action)
    {
        var im=Art(parent,name,path,x,y,w,h);im.raycastTarget=true;
        var button=im.gameObject.AddComponent<Button>();button.targetGraphic=im;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        button.onClick.AddListener(()=>action());RuruSettingsButtonFeedback.Attach(button);return button;
    }
    private static TMP_Text Label(Transform parent,string name,string value,float x,float y,float w,float h,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft)
    {
        var label=RuruConsoleUI.Text(parent,name,value,0,0,1,1,size,color,align);
        Pixels(label.rectTransform,x,y,w,h);label.characterSpacing=0;return label;
    }
    public void Show()
    {
        var save=SaveManager.Instance;
        data=save!=null?save.Data:null;
        clears=StoryFlow.CountClears(data,Resources.Load<SongSelectChartCatalog>("SongSelectChartCatalog"));
#if UNITY_EDITOR
        RuruEditorQARunner.ApplyStoryPreview(Resources.Load<StoryFlowSettings>("StoryFlowSettings"),ref data,ref clears);
#endif
        episodes.Clear();
        var asset=Resources.Load<StoryFlowSettings>("StoryFlowSettings");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        if(asset!=null&&asset.episodes!=null)
            foreach(var e in asset.episodes)
                if(e!=null&&e.story!=null&&e.story.HasLines&&seen.Add(e.story.Id))episodes.Add(e);
        selected=Mathf.Clamp(selected,0,Mathf.Max(0,episodes.Count-1));
        page=selected/PageSize;
        root.transform.SetAsLastSibling();RuruMenuFade.Open(root);
        RuruSfx.NotifyUnlock();
        if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
        Refresh();
        AnimateRows();
        AnimateDetail();
    }
    public void Hide()
    {
        root.SetActive(false);
        if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
    }
    private bool Complete(StoryEpisode e)=>data!=null&&data.completedStoryIds!=null&&data.completedStoryIds.Contains(e.story.Id);
    private bool Unlocked(StoryEpisode e)=>StoryFlow.IsUnlocked(e,data,clears);
    private void Refresh()
    {
        int watched=0;foreach(var e in episodes)if(Complete(e))watched++;
        count.text=RuruLocale.Format("클리어 {0}곡    감상 {1} / {2}",clears,watched,episodes.Count);
        int pages=Mathf.Max(1,(episodes.Count+PageSize-1)/PageSize);
        pageText.text=(page+1)+" / "+pages;
        previous.interactable=page>0;next.interactable=page+1<pages;
        for(int i=0;i<PageSize;i++)
        {
            int id=page*PageSize+i;
            rows[i].gameObject.SetActive(id<episodes.Count);
            accents[i].gameObject.SetActive(id<episodes.Count);
            if(id>=episodes.Count){accents[i].enabled=false;continue;}
            var e=episodes[id];bool open=Unlocked(e),complete=Complete(e),active=id==selected;
            var image=rows[i].targetGraphic as Image;
            image.color=Color.white;
            image.sprite=LoadArt("Library/"+EpisodeRowAsset(open,complete,active));
            image.overrideSprite=null;
            image.color=EpisodeRowTint(image.sprite!=null?image.sprite.name:null);
            RuruSettingsButtonFeedback.SetPersistentSelection(rows[i],active);
            icons[i].sprite=LoadArt(open?"Library/L06_BookIcon":"Library/L07_LockIcon");
            accents[i].enabled=active;
            numbers[i].text=e.prologue?"00":id.ToString("00");
            numbers[i].color=EpisodeNumberColor(open);
            RuruLocale.Render(titles[i],open?e.story.title:"???");
            titles[i].color=EpisodeTitleColor(open);
            RuruLocale.Render(states[i],!open?"잠김":complete?"감상 완료":"미감상");
            states[i].color=EpisodeStateColor(open,complete);
        }
        if(episodes.Count==0){RuruLocale.Render(detailTitle,"등록된 이야기 없음");detailCondition.text="";RuruLocale.Render(synopsis,"스토리 편집기에서 에피소드를 추가할 수 있습니다.");duration.text="";cover.enabled=false;readButton.interactable=false;return;}
        var current=episodes[selected];bool available=Unlocked(current);
        RuruLocale.Render(detailTitle,available?current.story.title:"???");
        detailCondition.text=current.prologue?RuruLocale.Translate("프롤로그"):current.requiredClears==0?RuruLocale.Translate("튜토리얼 이후"):RuruLocale.Format("서로 다른 일반곡 {0} / {1}곡 클리어",Mathf.Min(clears,current.requiredClears),current.requiredClears);
        if(!available&&!string.IsNullOrEmpty(current.prerequisiteId))detailCondition.text+=RuruLocale.Translate(" · 이전 이야기");
#if UNITY_EDITOR
        if(RuruEditorQARunner.StoryUnlockAll)detailCondition.text="QA · 전체 임시 해금";
#endif
        RuruLocale.Render(synopsis,available?current.synopsis:"조건을 충족하면 이야기를 감상할 수 있습니다.");
        RuruLocale.Render(duration,available?(string.IsNullOrEmpty(current.category)?"본편":current.category):"미해금");
        readButton.interactable=available;
        RuruLocale.Render(readCaption,Complete(current)?"다시 보기":"감상하기");
        Sprite art=null;
        if(available)
            foreach(var line in current.story.lines)
                if(line!=null){art=RuruDialogueLayout.StoryBackground(line,current.story.background);if(art!=null)break;}
        cover.sprite=art;cover.enabled=art!=null;
        if(art!=null)cover.GetComponent<AspectRatioFitter>().aspectRatio=art.rect.width/art.rect.height;
    }
    private void SelectSlot(int slot)
    {
        int id=page*PageSize+slot;if(id<0||id>=episodes.Count||!gate.TryAccept(.08f))return;
        bool changed=selected!=id;
        selected=id;Refresh();
        if(changed)AnimateDetail();
    }
    private void ChangePage(int delta)
    {
        int target=Mathf.Clamp(page+delta,0,Mathf.Max(0,(episodes.Count-1)/PageSize));
        if(target==page||!gate.TryAccept(.08f))return;
        page=target;selected=page*PageSize;Refresh();AnimateRows();AnimateDetail();
    }
    private void AnimateRows()
    {
        for(int i=0;i<rows.Length;i++)
        {
            if(!rows[i].gameObject.activeInHierarchy)continue;
            RuruMenuFade.Reveal(rows[i],.45f,.19f,i*.024f);
            if(accents[i].enabled)RuruMenuFade.Reveal(accents[i],.45f,.19f,i*.024f);
        }
        RuruMenuFade.Reveal(readButton,.60f,.20f,.08f);
    }
    private void AnimateDetail()
    {
        RuruMenuFade.Reveal(cover,.45f,.22f,0f);
        int i=0;
        foreach(var label in new[]{detailTitle,detailCondition,synopsis,duration})
            RuruMenuFade.Reveal(label,.58f,.18f,.018f*i++);
        for(int row=0;row<accents.Length;row++)
            if(accents[row].enabled&&accents[row].gameObject.activeInHierarchy)
                RuruMenuFade.Reveal(accents[row],.40f,.16f,0f);
    }
    private void Read()
    {
        if(episodes.Count==0||!Unlocked(episodes[selected])||!gate.TryAccept())return;
        play(episodes[selected]);
    }
    private void Close(){if(gate.TryAccept())close();}
    public void Tick()
    {
        if(SceneLoadingTransition.IsLoading)return;
        if(Input.GetKeyDown(KeyCode.Escape)){Close();return;}
        if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)){Read();return;}
        int d=Input.GetKeyDown(KeyCode.UpArrow)?-1:Input.GetKeyDown(KeyCode.DownArrow)?1:0;
        if(d==0&&Input.mouseScrollDelta.y!=0)d=Input.mouseScrollDelta.y>0?-1:1;
        if(d!=0&&episodes.Count>0&&gate.TryAccept(.08f))
        {
            int old=selected,oldPage=page;
            selected=Mathf.Clamp(selected+d,0,episodes.Count-1);
            page=selected/PageSize;Refresh();
            if(oldPage!=page)AnimateRows();
            if(old!=selected)AnimateDetail();
        }
    }
}
