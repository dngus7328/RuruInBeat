using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using LuluInBeat.MouseMode.ChartSystem;

// Isolated settings practice: real note artwork and hit audio, no chart,
// progression or saved score. Aim is intentionally not tested here.
[DisallowMultipleComponent]
public sealed class RuruSettingsPlayPreview : MonoBehaviour, IPointerDownHandler
{
    private readonly Vector2[] positions={new Vector2(135,145),new Vector2(332,150),new Vector2(135,382),new Vector2(332,382)};
    private readonly float[] beats={2.9f,3.4f,3.9f,4.4f};
    private readonly bool[] right={false,true,false,true};
    private readonly bool[] resolved=new bool[4],available=new bool[4];
    private readonly RectTransform[] bodies=new RectTransform[4];
    private readonly Image[] rings=new Image[4],targets=new Image[4],bursts=new Image[4];
    private readonly CanvasGroup[] bodyGroups=new CanvasGroup[4];
    private readonly float[] flashed={-100,-100,-100,-100};
    private readonly Color[] impactColors=new Color[4];
    private RuruSettingsPopLayout owner;
    private RectTransform field;
    private NoteSoundManager sound;
    private TMP_Text result,combo;
    private Sprite disc,ring,square,approach;
    private Texture2D discTex,ringTex,squareTex,approachTex;
    private double start;
    private int streak;
    private bool running;
    // Same production travel baseline and ring scale; the note is scaled down
    // to fit the existing 467x542 practice area, not a full gameplay field.
    private const float Diameter=78f,Period=5.25f,Lead=1.75f,RingScale=3.3f;

    public void Initialize(RuruSettingsPopLayout layout)
    {
        owner=layout;field=(RectTransform)transform;
        var hit=gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
        disc=MakeSprite(discTex=MouseModeChartPlayer.MakeTexture(false,false));
        ring=MakeSprite(ringTex=MouseModeChartPlayer.MakeTexture(true,false));
        square=MakeSprite(squareTex=MouseModeChartPlayer.MakeTexture(false,true));
        approach=MakeSprite(approachTex=MouseModeChartPlayer.MakeApproachTexture());
        combo=RuruConsoleUI.Text(field,"ComboPreview","",.2f,.43f,.8f,.56f,46,Color.white,TextAlignmentOptions.Center);
        combo.text="";
        for(int i=0;i<4;i++)
            rings[i]=MakeImage("Approach_"+i,approach,positions[i],Diameter*1.04f,NoteColor(i));
        for(int i=0;i<4;i++)
        {
            var root=new GameObject("Note_"+i,typeof(RectTransform),typeof(CanvasGroup));
            root.transform.SetParent(field,false);
            bodies[i]=(RectTransform)root.transform;
            RuruSettingsPopLayout.Place(bodies[i],positions[i].x-Diameter*.5f,positions[i].y-Diameter*.5f,Diameter,Diameter);
            bodyGroups[i]=root.GetComponent<CanvasGroup>();bodyGroups[i].blocksRaycasts=false;bodyGroups[i].interactable=false;
            MouseModeChartPlayer.CreateNoteBody(bodies[i],Kind(i),Diameter,NoteColor(i),disc,ring,square,
                out _,out RectTransform target,out _,out _);
            targets[i]=target.GetComponent<Image>();
            var label=RuruConsoleUI.Text(bodies[i],right[i]?"RightLabel":"LeftLabel",right[i]?"R":"L",0,0,1,1,Diameter*.38f,new Color(.98f,.98f,1f,1f),TextAlignmentOptions.Center);
            label.enableAutoSizing=false;label.fontStyle=FontStyles.Bold;
            bursts[i]=MakeImage("Impact_"+i,ring,positions[i],Diameter,Color.white);
            SetVisible(i,false);bursts[i].enabled=false;
        }
        result=RuruConsoleUI.Text(field,"Judgement","",.08f,.045f,.92f,.15f,28,Color.white,TextAlignmentOptions.Center);
        result.text="";
        var voice=new GameObject("PracticeAudio",typeof(AudioSource));
        voice.transform.SetParent(transform,false);
        sound=voice.AddComponent<NoteSoundManager>();
    }
    private MouseModeNoteKind Kind(int i)=>right[i]?MouseModeNoteKind.Right:MouseModeNoteKind.Left;
    private Color NoteColor(int i)=>MouseModeChartPlayer.ReadableNoteColor(Kind(i));
    private static Sprite MakeSprite(Texture2D tex)
        =>Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
    private Image MakeImage(string name,Sprite sprite,Vector2 center,float size,Color tint)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));
        go.transform.SetParent(transform,false);
        var image=go.GetComponent<Image>();image.sprite=sprite;image.color=tint;image.raycastTarget=false;
        PlaceCentered(image.rectTransform,center,size);
        return image;
    }
    private static void PlaceCentered(RectTransform rt,Vector2 center,float size)
        =>RuruSettingsPopLayout.Place(rt,center.x-size*.5f,center.y-size*.5f,size,size);
    private void SetVisible(int i,bool visible)
    {
        if(bodies[i]==null)return;
        bodies[i].gameObject.SetActive(visible);rings[i].enabled=visible;
    }
    private void Restart()
    {
        start=AudioSettingsClock();streak=0;result.text="";combo.text="";
        for(int i=0;i<4;i++){resolved[i]=available[i]=false;flashed[i]=-100;SetVisible(i,false);bursts[i].enabled=false;}
    }
    private static double AudioSettingsClock()=>AudioSettings.dspTime;
    private void StopPractice()
    {
        if(running)foreach(var source in GetComponentsInChildren<AudioSource>(true))source.Stop();
        running=false;
    }
    private void OnDisable()=>StopPractice();
    private void Update()
    {
        if(owner==null||result==null)return;
        if(!owner.IsOpen||!Application.isFocused||AudioListener.pause||SceneLoadingTransition.IsLoading)
        {StopPractice();for(int i=0;i<4;i++){SetVisible(i,false);bursts[i].enabled=false;}return;}
        if(!running){Restart();running=true;}
        float now=(float)(AudioSettingsClock()-start);
        if(now>=Period){Restart();now=0;}
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        float lead=MouseModeChartPlayer.ApproachTravelForSpeed(Lead,data!=null?data.noteSpeed:5f);
        float offset=(float)MouseModeChartPlayer.JudgeOffsetMillisecondsToSeconds(data!=null?data.judgeOffset:0);
        float judged=now+offset;
        int order=0;
        for(int i=0;i<4;i++)
        {
            if(!resolved[i]&&judged>beats[i]+MouseModeChartPlayer.DefaultGoodWindow)
            {resolved[i]=true;ShowResult(NoteSoundManager.NoteJudgement.Miss); /* quiet while adjusting settings */}
            bool visible=!resolved[i]&&now>=beats[i]-lead;
            available[i]=visible;SetVisible(i,visible);
            if(visible)
            {
                order++;
                float pending=beats[i]-now;
                float remaining=Mathf.Clamp01(pending/lead);
                float visibility=MouseModeChartPlayer.RhythmPreviewVisibility(order,pending);
                bool current=order==1;
                bodyGroups[i].alpha=visibility*MouseModeChartPlayer.RhythmBodyPriority(order,pending,current,false);
                float size=Diameter*1.04f*MouseModeChartPlayer.ApproachScaleAt(beats[i],now,lead,RingScale);
                PlaceCentered(rings[i].rectTransform,positions[i],size);
                Color color=Color.Lerp(NoteColor(i),new Color(.97f,.96f,1f,1f),current?Mathf.Clamp01((.20f-pending)/.20f)*.48f:0f);
                color.a=.84f*MouseModeChartPlayer.ApproachVisibilityForOrder(order,remaining,current,false)*visibility;
                rings[i].color=color;
                targets[i].color=new Color(.97f,.96f,1f,MouseModeChartPlayer.HitGuideOpacityAt(beats[i],now,lead,current));
            }
            float fade=(Time.unscaledTime-flashed[i])/.28f;
            bursts[i].enabled=fade<1f&&fade>=0f&&(data==null||data.effectDisplay);
            if(bursts[i].enabled)
            {
                PlaceCentered(bursts[i].rectTransform,positions[i],Diameter*Mathf.Lerp(1f,1.65f,fade));
                Color impact=impactColors[i];impact.a=1f-fade;bursts[i].color=impact;
            }
        }
        float brightness=data!=null?Mathf.Clamp01(data.brightness/100f):1f;
        var bg=transform.parent.GetComponent<Image>();if(bg!=null)bg.color=new Color(brightness,brightness,brightness,1);
        combo.color=new Color(1,1,1,data!=null?data.comboOpacity:.25f);
    }

    // All points within the practice rectangle are valid. Pick the nearest
    // available matching tap, not the note nearest to the mouse position.
    public static int FindTapIndex(float judged,bool rightButton,float[] beats,bool[] kinds,bool[] available,float window)
    {
        int index=-1;float best=float.PositiveInfinity;
        for(int i=0;i<beats.Length;i++)
        {
            if(!available[i]||kinds[i]!=rightButton)continue;
            float delta=Mathf.Abs(judged-beats[i]);
            if(delta<=window&&delta<best){index=i;best=delta;}
        }
        return index;
    }
    private void ShowResult(NoteSoundManager.NoteJudgement grade)
    {
        if(grade==NoteSoundManager.NoteJudgement.Miss){streak=0;combo.text="";}
        else {streak++;combo.text=streak.ToString();}
        result.text=grade.ToString().ToUpperInvariant();
        result.color=MouseModeChartPlayer.JudgementColor(result.text);
    }
    public void OnPointerDown(PointerEventData e)
    {
        if(!running||owner==null||!owner.IsOpen||!Application.isFocused||AudioListener.pause||SceneLoadingTransition.IsLoading)return;
        if(e.button!=PointerEventData.InputButton.Left&&e.button!=PointerEventData.InputButton.Right)return;
        if(!RectTransformUtility.RectangleContainsScreenPoint(field,e.position,e.pressEventCamera))return;
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        float raw=(float)(AudioSettingsClock()-start);
        if(raw>=Period)return;
        float lead=MouseModeChartPlayer.ApproachTravelForSpeed(Lead,data!=null?data.noteSpeed:5f);
        float now=raw+(float)MouseModeChartPlayer.JudgeOffsetMillisecondsToSeconds(data!=null?data.judgeOffset:0);
        for(int i=0;i<4;i++)available[i]=!resolved[i]&&raw>=beats[i]-lead;
        bool isRight=e.button==PointerEventData.InputButton.Right;
        var type=isRight?NoteSoundManager.NoteSoundType.RightTap:NoteSoundManager.NoteSoundType.Normal;
        int index=FindTapIndex(now,isRight,beats,right,available,MouseModeChartPlayer.DefaultGoodWindow);
        if(index<0)
        {
            ShowResult(NoteSoundManager.NoteJudgement.Miss);
            sound?.PlayJudgement(type,NoteSoundManager.NoteJudgement.Miss);
            return;
        }
        float distance=Mathf.Abs(now-beats[index]);
        var grade=distance<=MouseModeChartPlayer.DefaultPerfectWindow?NoteSoundManager.NoteJudgement.Perfect:
            distance<=MouseModeChartPlayer.DefaultGreatWindow?NoteSoundManager.NoteJudgement.Great:NoteSoundManager.NoteJudgement.Good;
        resolved[index]=true;flashed[index]=Time.unscaledTime;
        ShowResult(grade);impactColors[index]=result.color;
        sound?.PlayJudgement(type,grade);
        SetVisible(index,false);
    }
    private void OnDestroy()
    {
        foreach(var sprite in new[]{disc,ring,square,approach})if(sprite!=null)Destroy(sprite);
        foreach(var tex in new[]{discTex,ringTex,squareTex,approachTex})if(tex!=null)Destroy(tex);
    }
}
