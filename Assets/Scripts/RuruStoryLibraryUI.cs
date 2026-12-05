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
    private readonly Image[] accents = new Image[6];
    private readonly TMP_Text count, pageText, detailTitle, detailCondition, synopsis, duration, readCaption;
    private readonly Image cover;
    private readonly Button previous, next, readButton;
    private int selected, page, clears;
    private SaveManager.SaveData data;
    private readonly RuruMenuInputGate gate = new RuruMenuInputGate();
    private const int PageSize = 6;
    private static readonly Color Panel = new Color32(45,37,61,255);
    private static readonly Color Row = new Color32(58,48,76,255);
    private static readonly Color32 Locked = new Color32(179,167,197,255);
    private static readonly Color32 ReadableNumber = new Color32(205,195,222,255);

    // Episode progress and navigation focus are independent. Locked wins over
    // a stale completion record; selection only changes shade and the existing accent.
    public static Color32 EpisodeRowColor(bool unlocked,bool complete,bool selected)
    {
        if(!unlocked)
            return selected?new Color32(62,55,76,255):new Color32(48,43,60,255);
        if(complete)
            return selected?new Color32(57,81,75,255):new Color32(48,66,63,255);
        return selected?new Color32(87,60,80,255):new Color32(73,51,69,255);
    }

    public static Color32 EpisodeStateColor(bool unlocked,bool complete)
        => !unlocked?Locked:complete?(Color32)RuruConsoleUI.Mint:(Color32)RuruConsoleUI.Rose;

    public static Color32 EpisodeTitleColor(bool unlocked)
        => unlocked?(Color32)RuruConsoleUI.Paper:Locked;

    public static Color32 EpisodeNumberColor(bool unlocked)
        => unlocked?ReadableNumber:Locked;
    public bool Visible => root.activeSelf;

    public RuruStoryLibraryUI(Transform canvas, Action<StoryEpisode> play, Action close)
    {
        this.play=play; this.close=close;
        var layer=RuruConsoleUI.Strip(canvas,"StoryLibrarySurface",0,0,1,1,RuruConsoleUI.Ink);
        root=layer.gameObject;
        layer.raycastTarget=true;
        var stage=RuruConsoleUI.Stage(layer.transform,"LibraryStage");
        var back=TextButton(stage,"Back","〈  돌아가기",.045f,.91f,.17f,.966f,24,Close);
        RuruConsoleUI.Text(stage,"Heading","스토리",.19f,.898f,.48f,.974f,46,RuruConsoleUI.Paper);
        count=RuruConsoleUI.Text(stage,"Progress","",.56f,.91f,.95f,.963f,23,RuruConsoleUI.Muted,TextAlignmentOptions.MidlineRight);
        RuruConsoleUI.Strip(stage,"HeaderRule",.045f,.882f,.955f,.884f,RuruConsoleUI.Lilac);
        RuruConsoleUI.Text(stage,"Section","에피소드",.05f,.81f,.40f,.866f,25,RuruConsoleUI.Lilac);
        for(int i=0;i<PageSize;i++)
        {
            int slot=i; float top=.793f-i*.108f;
            var image=RuruConsoleUI.Strip(stage,"Episode_"+(i+1),.05f,top-.092f,.525f,top,Row);
            image.raycastTarget=true;
            var b=image.gameObject.AddComponent<Button>(); rows[i]=b;
            b.targetGraphic=image;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            b.transition=Selectable.Transition.None;
            b.onClick.AddListener(()=>SelectSlot(slot));
            accents[i]=RuruConsoleUI.Strip(image.transform,"Accent",0,0,.007f,1,RuruConsoleUI.Lilac);
            numbers[i]=RuruConsoleUI.Text(image.transform,"Number","",.035f,.14f,.115f,.86f,24,RuruConsoleUI.Muted);
            titles[i]=RuruConsoleUI.Text(image.transform,"Title","",.135f,.12f,.755f,.88f,29,RuruConsoleUI.Paper);
            titles[i].fontSizeMin=20;
            states[i]=RuruConsoleUI.Text(image.transform,"State","",.76f,.15f,.965f,.85f,21,RuruConsoleUI.Muted,TextAlignmentOptions.MidlineRight);
        }
        var divider=RuruConsoleUI.Strip(stage,"Divider",.55f,.13f,.551f,.86f,new Color32(100,86,128,255));
        var panel=RuruConsoleUI.Strip(stage,"Detail",.575f,.137f,.95f,.859f,Panel);
        cover=RuruConsoleUI.Strip(panel.transform,"Artwork",.045f,.51f,.955f,.965f,Color.white);
        cover.preserveAspect=true;
        detailTitle=RuruConsoleUI.Text(panel.transform,"EpisodeTitle","",.055f,.408f,.945f,.505f,36,RuruConsoleUI.Paper);
        detailTitle.fontSizeMin=23;
        detailCondition=RuruConsoleUI.Text(panel.transform,"Condition","",.055f,.353f,.945f,.407f,22,RuruConsoleUI.Lilac);
        synopsis=RuruConsoleUI.Text(panel.transform,"Synopsis","",.055f,.18f,.945f,.34f,25,RuruConsoleUI.Paper,TextAlignmentOptions.TopLeft);
        synopsis.fontSizeMin=21;synopsis.enableWordWrapping=true;synopsis.overflowMode=TextOverflowModes.Ellipsis;
        duration=RuruConsoleUI.Text(panel.transform,"Meta","",.055f,.10f,.55f,.164f,20,RuruConsoleUI.Muted);
        readButton=RuruConsoleUI.Key(panel.transform,"Read","감상하기",.58f,.058f,.945f,.157f,true,Read);
        readCaption=readButton.GetComponentInChildren<TMP_Text>();
        readCaption.fontSizeMax=26;
        previous=TextButton(stage,"Previous","〈",.05f,.075f,.10f,.13f,30,()=>ChangePage(-1));
        pageText=RuruConsoleUI.Text(stage,"Page","",.11f,.075f,.235f,.13f,22,RuruConsoleUI.Muted,TextAlignmentOptions.Center);
        next=TextButton(stage,"Next","〉",.245f,.075f,.295f,.13f,30,()=>ChangePage(1));
        RuruConsoleUI.Text(stage,"Controls","↑ ↓  선택    Enter  감상    Esc  돌아가기",.32f,.072f,.95f,.13f,20,RuruConsoleUI.Muted,TextAlignmentOptions.MidlineRight);
    }
    private static Button TextButton(Transform parent,string name,string title,float l,float b,float r,float t,float size,Action action)
    {
        var hit=RuruConsoleUI.Strip(parent,name,l,b,r,t,Color.clear);hit.raycastTarget=true;
        var text=RuruConsoleUI.Text(hit.transform,"Label",title,0,0,1,1,size,RuruConsoleUI.Paper,TextAlignmentOptions.Center);
        var button=hit.gameObject.AddComponent<Button>();button.targetGraphic=text;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        var colors=button.colors;colors.highlightedColor=RuruConsoleUI.Lilac;colors.pressedColor=RuruConsoleUI.Rose;button.colors=colors;
        button.onClick.AddListener(()=>action());return button;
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
            if(id>=episodes.Count)continue;
            var e=episodes[id];bool open=Unlocked(e),complete=Complete(e),active=id==selected;
            var image=rows[i].targetGraphic as Image;
            image.color=EpisodeRowColor(open,complete,active);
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
        page=target;selected=page*PageSize;Refresh();AnimateDetail();
    }
    private void AnimateDetail()
    {
        RuruMenuFade.Refresh(cover,.45f);
        foreach(var label in new[]{detailTitle,detailCondition,synopsis,duration})
            RuruMenuFade.Refresh(label,.58f);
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
            int old=selected;
            selected=Mathf.Clamp(selected+d,0,episodes.Count-1);
            page=selected/PageSize;Refresh();
            if(old!=selected)AnimateDetail();
        }
    }
}
