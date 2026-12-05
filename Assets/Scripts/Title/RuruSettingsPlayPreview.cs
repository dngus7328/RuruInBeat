using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using LuluInBeat.MouseMode.ChartSystem;

// Standalone settings practice: four short taps, no chart/save/progression
// events. Reuses the production ring timing, note palette and hitsound player.
[DisallowMultipleComponent]
public sealed class RuruSettingsPlayPreview : MonoBehaviour, IPointerDownHandler
{
    private readonly Vector2[] positions={new Vector2(126,130),new Vector2(332,150),new Vector2(134,352),new Vector2(320,358)};
    private readonly float[] beats={2.9f,3.4f,3.9f,4.4f};
    private readonly Image[] bodies=new Image[4],rings=new Image[4],outlines=new Image[4],bursts=new Image[4];
    private readonly TMP_Text[] letters=new TMP_Text[4];
    private readonly bool[] resolved=new bool[4];
    private readonly float[] flashed={-100,-100,-100,-100};
    private RuruSettingsPopLayout owner;
    private RectTransform field;
    private NoteSoundManager sound;
    private TMP_Text result,combo;
    private Sprite disc,ring;
    private Texture2D discTex,ringTex;
    private float start;
    private int streak;
    private bool running;
    private const float Diameter=78f,Period=5.25f;
    private const float Lead=1.4f;
    private const float RingScale=1.8f;
    public void Initialize(RuruSettingsPopLayout layout)
    {
        owner=layout;field=(RectTransform)transform;
        var hit=gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
        disc=MakeDisc(false,out discTex);ring=MakeDisc(true,out ringTex);
        for(int i=0;i<4;i++)
        {
            Color c=MouseModeChartPlayer.ReadableNoteColor(i==1?MouseModeNoteKind.Right:MouseModeNoteKind.Left);
            outlines[i]=MakeImage("Outline_"+i,disc,positions[i],Diameter,new Color32(29,22,43,255));
            bodies[i]=MakeImage("Note_"+i,disc,positions[i],Diameter-8,c);
            rings[i]=MakeImage("Approach_"+i,ring,positions[i],Diameter,c);
            letters[i]=RuruConsoleUI.Text(field,"Input_"+i,i==1?"R":"L",0,0,0,0,34,new Color32(36,29,52,255),TextAlignmentOptions.Center);
            RuruSettingsPopLayout.Place(letters[i].rectTransform,positions[i].x-36,positions[i].y-36,72,72);
            bursts[i]=MakeImage("Impact_"+i,ring,positions[i],Diameter,Color.white);
            SetVisible(i,false);bursts[i].enabled=false;
        }
        result=RuruConsoleUI.Text(field,"Judgement","",.08f,.045f,.92f,.15f,28,Color.white,TextAlignmentOptions.Center);
        result.text="";
        combo=RuruConsoleUI.Text(field,"ComboPreview","",.2f,.43f,.8f,.56f,46,Color.white,TextAlignmentOptions.Center);
        combo.text="";combo.transform.SetAsFirstSibling();
        var voice=new GameObject("PracticeAudio",typeof(AudioSource));voice.transform.SetParent(transform,false);
        sound=voice.AddComponent<NoteSoundManager>();
    }
    private Sprite MakeDisc(bool outline,out Texture2D tex)
    {
        const int size=128;
        tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
        tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
        var colors=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float r=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(64,64));
            float a=Mathf.Clamp01(62-r);
            if(outline)a*=Mathf.Clamp01(r-55);
            colors[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(a*255));
        }
        tex.SetPixels32(colors);tex.Apply(false,true);
        return Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f));
    }
    private Image MakeImage(string name,Sprite sprite,Vector2 center,float size,Color tint)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));
        go.transform.SetParent(transform,false);
        var image=go.GetComponent<Image>();image.sprite=sprite;image.color=tint;image.raycastTarget=false;
        RuruSettingsPopLayout.Place(image.rectTransform,center.x-size*.5f,center.y-size*.5f,size,size);
        return image;
    }
    private void SetVisible(int i,bool visible)
    {
        if(bodies[i]==null)return;
        outlines[i].enabled=bodies[i].enabled=rings[i].enabled=letters[i].enabled=visible;
    }
    private void Restart()
    {
        start=Time.unscaledTime;streak=0;result.text="";combo.text="";
        for(int i=0;i<4;i++){resolved[i]=false;flashed[i]=-100;SetVisible(i,false);bursts[i].enabled=false;}
    }
    private void OnDisable()
    {
        running=false;
        foreach(var source in GetComponentsInChildren<AudioSource>(true))source.Stop();
    }
    private void Update()
    {
        if(owner==null||result==null)return;
        if(!owner.IsOpen||!Application.isFocused){running=false;for(int i=0;i<4;i++){SetVisible(i,false);bursts[i].enabled=false;}return;}
        if(!running){Restart();running=true;}
        float now=Time.unscaledTime-start;
        if(now>=Period){Restart();now=0;}
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        float lead=MouseModeChartPlayer.ApproachTravelForSpeed(Lead,data!=null?data.noteSpeed:5f);
        float offset=(float)MouseModeChartPlayer.JudgeOffsetMillisecondsToSeconds(data!=null?data.judgeOffset:0);
        float judged=now+offset;
        for(int i=0;i<4;i++)
        {
            if(!resolved[i]&&judged>beats[i]+MouseModeChartPlayer.DefaultGoodWindow)
            {resolved[i]=true;streak=0;result.text="MISS";combo.text="";}
            bool visible=!resolved[i]&&now>=beats[i]-lead;
            SetVisible(i,visible);
            if(visible)
            {
                float size=Diameter*MouseModeChartPlayer.ApproachScaleAt(beats[i],now,lead,RingScale);
                RuruSettingsPopLayout.Place(rings[i].rectTransform,positions[i].x-size*.5f,positions[i].y-size*.5f,size,size);
            }
            float fade=(Time.unscaledTime-flashed[i])/.28f;
            bursts[i].enabled=fade<1f&&fade>=0f&&(data==null||data.effectDisplay);
            if(bursts[i].enabled)
            {
                float size=Diameter*Mathf.Lerp(1f,i==3?2.25f:1.65f,fade);
                RuruSettingsPopLayout.Place(bursts[i].rectTransform,positions[i].x-size*.5f,positions[i].y-size*.5f,size,size);
                bursts[i].color=new Color(1,1,1,1-fade);
            }
        }
        float brightness=data!=null?Mathf.Clamp01(data.brightness/100f):1f;
        var bg=transform.parent.GetComponent<Image>();if(bg!=null)bg.color=new Color(brightness,brightness,brightness,1);
        combo.color=new Color(1,1,1,data!=null?data.comboOpacity:.25f);
    }
    public void OnPointerDown(PointerEventData e)
    {
        if(!running||owner==null||!owner.IsOpen)return;
        if(e.button!=PointerEventData.InputButton.Left&&e.button!=PointerEventData.InputButton.Right)return;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(field,e.position,e.pressEventCamera,out var local))return;
        Vector2 p=new Vector2(local.x-field.rect.xMin,field.rect.yMax-local.y);
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        float now=Time.unscaledTime-start+(float)MouseModeChartPlayer.JudgeOffsetMillisecondsToSeconds(data!=null?data.judgeOffset:0);
        for(int i=0;i<4;i++)
        {
            if(resolved[i]||!bodies[i].enabled||Vector2.Distance(p,positions[i])>Diameter*.5f)continue;
            if((i==1)!=(e.button==PointerEventData.InputButton.Right))continue;
            float distance=Mathf.Abs(now-beats[i]);
            if(distance>MouseModeChartPlayer.DefaultGoodWindow)continue;
            resolved[i]=true;flashed[i]=Time.unscaledTime;streak++;
            var grade=distance<=MouseModeChartPlayer.DefaultPerfectWindow?NoteSoundManager.NoteJudgement.Perfect:
                distance<=MouseModeChartPlayer.DefaultGreatWindow?NoteSoundManager.NoteJudgement.Great:NoteSoundManager.NoteJudgement.Good;
            result.text=grade.ToString().ToUpperInvariant();combo.text=streak.ToString();
            sound?.PlayJudgement(i==1?NoteSoundManager.NoteSoundType.RightTap:NoteSoundManager.NoteSoundType.Normal,grade);
            SetVisible(i,false);break;
        }
    }
    private void OnDestroy(){if(disc!=null)Destroy(disc);if(ring!=null)Destroy(ring);if(discTex!=null)Destroy(discTex);if(ringTex!=null)Destroy(ringTex);}
}
