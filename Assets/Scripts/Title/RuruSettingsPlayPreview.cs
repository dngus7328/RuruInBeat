using System;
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
    private readonly float[] beats={PracticeNoteTime(0),PracticeNoteTime(1),PracticeNoteTime(2),PracticeNoteTime(3)};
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
    private TMP_Text combo;
    // One independent, non-interactive verdict per resolved note. These are
    // siblings of the notes so removing a note does not remove its feedback.
    private readonly TMP_Text[] verdicts=new TMP_Text[4],timings=new TMP_Text[4];
    private readonly RectTransform[] verdictRoots=new RectTransform[4],verdictVisuals=new RectTransform[4];
    private readonly CanvasGroup[] verdictGroups=new CanvasGroup[4];
    private readonly string[] verdictGrades=new string[4];
    private readonly Vector2[] verdictOrigins=new Vector2[4];
    private readonly float[] verdictStarted=new float[4];
    private Sprite disc,ring,square,approach;
    private Texture2D discTex,ringTex,squareTex,approachTex;
    private double start, completedAt=-1d;
    private AudioSource beatVoice;
    private AudioClip beatClip;
    private bool warnedBeatAudio;
    private bool ownsMusicDuck;
    private int streak;
    private bool running;
    // Same production travel baseline and ring scale; the note is scaled down
    // to fit the existing 467x542 practice area, not a full gameplay field.
    private const float Diameter=78f,Lead=1.75f,RingScale=3.3f;
    public const int PracticeBpm=120, PracticeSampleRate=48000;
    public const float BeatInterval=.5f,PracticePeriod=5f;
    private const int FirstNoteBeat=5,BeatCount=8;
    private const float ScheduleLead=.20f;
    private const float BeatGain=.55f;
    private const float FinishHold=.16f,FinishFade=.36f;
    // The actual Mouse/Tutorial scene settings, not the script defaults.
    // Only the overall reference-pixel scale changes for the practice field.
    private const float VerdictRatio=Diameter/MouseRhythmPresentationUI.ReferenceNoteDiameter;
    private const float VerdictLifetime=MouseRhythmPresentationUI.ReferenceFeedbackLifetime;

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
        CreateVerdictVisuals();
        var voice=new GameObject("PracticeAudio",typeof(AudioSource));
        voice.transform.SetParent(transform,false);
        sound=voice.AddComponent<NoteSoundManager>();
        PrepareBeatAudio();
    }
    private void CreateVerdictVisuals()
    {
        for(int i=0;i<verdicts.Length;i++)
        {
            var go=new GameObject("PracticeJudge_"+i,typeof(RectTransform));
            go.layer=field.gameObject.layer;
            var root=(RectTransform)go.transform;
            root.SetParent(field,false);
            root.anchorMin=root.anchorMax=new Vector2(0f,1f);
            root.pivot=new Vector2(.5f,.5f);
            root.sizeDelta=new Vector2(210f,42f);
            verdictRoots[i]=root;
            verdictVisuals[i]=MouseRhythmPresentationUI.CreateJudgementVisual(root,"",null,
                RuruConsoleUI.Font(),MouseRhythmPresentationUI.ReferenceJudgementFontSize,
                MouseRhythmPresentationUI.ReferenceJudgementLetterSpacing,out verdictGroups[i],true);
            verdicts[i]=verdictVisuals[i].GetComponent<TMP_Text>();
            timings[i]=verdictVisuals[i].Find("RhythmTimingText").GetComponent<TMP_Text>();
            root.gameObject.SetActive(false);
        }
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
    // Four audible count-in beats, followed by four targets. One immutable
    // PCM cycle and the judgement clock use the same exact sample grid.
    public static float PracticeNoteTime(int index)
        =>(FirstNoteBeat+index)*BeatInterval;

    public static float ReferenceBeatTime(int index)
        =>(index+1)*BeatInterval;

    public static float ReferenceGain(float master,float effects)
        =>Mathf.Clamp01(master)*Mathf.Clamp01(effects)*BeatGain;

    // Original, short damped percussive reference tones. They are not the
    // gameplay hit sounds and play even when the player never clicks.
    public static float[] BuildReferenceSamples()
    {
        int length=Mathf.RoundToInt(PracticePeriod*PracticeSampleRate);
        var pcm=new float[length];
        for(int beat=0;beat<BeatCount;beat++)
        {
            bool target=beat>=FirstNoteBeat-1;
            int onset=Mathf.RoundToInt(ReferenceBeatTime(beat)*PracticeSampleRate);
            int count=Mathf.RoundToInt((target?.105f:.075f)*PracticeSampleRate);
            double frequency=target?1046.50:523.25;
            for(int n=0;n<count;n++)
            {
                double seconds=n/(double)PracticeSampleRate;
                double attack=Math.Min(1d,seconds/.0015d);
                double tail=Math.Min(1d,(count-1-n)/(PracticeSampleRate*.008d));
                double envelope=attack*tail*Math.Exp(-seconds/(target?.035d:.024d));
                double phase=2d*Math.PI*frequency*seconds;
                double wave=.80d*Math.Sin(phase)+.14d*Math.Sin(2d*phase)+.06d*Math.Sin(3d*phase);
                pcm[onset+n]=(float)(wave*envelope*(target?.75d:.65d));
            }
        }
        return pcm;
    }

    private void PrepareBeatAudio()
    {
        var go=new GameObject("PracticeBeatReference",typeof(AudioSource));
        go.transform.SetParent(transform,false);
        beatVoice=go.GetComponent<AudioSource>();
        beatVoice.playOnAwake=false;
        beatVoice.loop=true;
        beatVoice.spatialBlend=0f;
        beatVoice.pitch=1f;
        beatVoice.priority=16;
        beatVoice.dopplerLevel=0f;
        beatVoice.volume=0f;
        var pcm=BuildReferenceSamples();
        beatClip=AudioClip.Create("Practice_120BPM_Reference",pcm.Length,1,PracticeSampleRate,false);
        if(beatClip!=null&&beatClip.SetData(pcm,0))beatVoice.clip=beatClip;
    }

    private void UpdateBeatVolume()
    {
        if(beatVoice==null)return;
        var save=SaveManager.Instance;
        var data=save!=null?save.Data:null;
        beatVoice.volume=ReferenceGain(data!=null?data.masterVolume:1f,data!=null?data.sfxVolume:1f);
    }

    private void SetMusicDuck(bool active)
    {
        if(ownsMusicDuck==active)return;
        ownsMusicDuck=active;
        if(owner!=null&&owner.PreviewMusicOwner!=null)
            owner.PreviewMusicOwner.SetPracticeMusicDuck(active);
    }

    private bool Restart()
    {
        if(beatVoice==null||beatVoice.clip==null)
        {
            if(!warnedBeatAudio){warnedBeatAudio=true;Debug.LogError("[SettingsPreview] Beat reference unavailable.");}
            return false;
        }
        UpdateBeatVolume();
        SetMusicDuck(true);
        // Scheduling in advance is independent of rendered frames. The loop
        // stays scheduled; later cycles never restart or re-phase audio.
        start=AudioSettingsClock()+ScheduleLead;
        beatVoice.Stop();
        beatVoice.PlayScheduled(start);
        ResetCycle();
        return true;
    }

    private void ResetCycle()
    {
        completedAt=-1d;streak=0;combo.text="";
        ClearVerdicts();
        for(int i=0;i<4;i++){resolved[i]=available[i]=false;flashed[i]=-100;SetVisible(i,false);bursts[i].enabled=false;}
    }

    private float PracticeTime() => (float)(AudioSettingsClock()-start);
    private static double AudioSettingsClock()=>AudioSettings.dspTime;

    private void StopPractice()
    {
        if(running)foreach(var source in GetComponentsInChildren<AudioSource>(true))source.Stop();
        else if(beatVoice!=null)beatVoice.Stop();
        running=false;
        SetMusicDuck(false);
        ClearVerdicts();
        if(combo!=null)combo.text="";
    }

    private void OnDisable()=>StopPractice();
    private void OnApplicationFocus(bool focused){if(!focused)StopPractice();}
    private void OnApplicationPause(bool paused){if(paused)StopPractice();}

    private void Update()
    {
        if(owner==null||combo==null)return;
        if(!owner.IsOpen||!Application.isFocused||AudioListener.pause||SceneLoadingTransition.IsLoading)
        {StopPractice();for(int i=0;i<4;i++){SetVisible(i,false);bursts[i].enabled=false;}return;}
        if(!running){if(!Restart())return;running=true;}
        UpdateBeatVolume();
        double elapsed=AudioSettingsClock()-start;
        // During the scheduling lead-in, no note or judgement is active.
        if(elapsed<0d)return;
        if(elapsed>=PracticePeriod)
        {
            // A delayed frame may skip one or more cycles. Advance on the
            // immutable DSP grid, never on frame time or the last click.
            double cycles=Math.Floor(elapsed/PracticePeriod);
            start+=cycles*PracticePeriod;
            elapsed-=cycles*PracticePeriod;
            ResetCycle();
        }
        float now=(float)elapsed;
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        float lead=MouseModeChartPlayer.ApproachTravelForSpeed(Lead,data!=null?data.noteSpeed:5f);
        float offset=(float)MouseModeChartPlayer.JudgeOffsetMillisecondsToSeconds(data!=null?data.judgeOffset:0);
        float judged=now+offset;
        int order=0;
        for(int i=0;i<4;i++)
        {
            if(!resolved[i]&&judged>beats[i]+MouseModeChartPlayer.DefaultGoodWindow)
            {resolved[i]=true;ShowResult(NoteSoundManager.NoteJudgement.Miss,i); /* quiet while adjusting settings */}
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
        float finishAlpha=completedAt<0d?1f:CompletionOpacity((float)(AudioSettingsClock()-completedAt));
        UpdateVerdicts();
        combo.color=new Color(1,1,1,(data!=null?data.comboOpacity:.25f)*finishAlpha);
        if(finishAlpha<=0f)combo.text="";
    }

    public static float CompletionOpacity(float secondsSinceFinish)
        =>1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((secondsSinceFinish-FinishHold)/FinishFade));

    private void MarkCompletion()
    {
        if(completedAt>=0d)return;
        for(int i=0;i<resolved.Length;i++)if(!resolved[i])return;
        completedAt=AudioSettingsClock();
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
    private void ClearVerdicts()
    {
        for(int i=0;i<verdicts.Length;i++)
        {
            verdictGrades[i]=null;
            if(verdictRoots[i]!=null)verdictRoots[i].gameObject.SetActive(false);
        }
    }

    // The actual chart player starts below the note using its 42px legacy
    // parent. Keep that relative location and reserve the animated text bounds.
    public static Vector2 VerdictOrigin(Vector2 center,Vector2 area,string grade)
    {
        return FitVerdictOrigin(center,area,grade,210f);
    }

    private static Vector2 FitVerdictOrigin(Vector2 center,Vector2 area,string grade,float width)
    {
        float peak=MouseModeChartPlayer.JudgementLabelImpact(grade)*
            MouseRhythmPresentationUI.ReferenceJudgementStartScale;
        float marginX=width*.5f*VerdictRatio*peak;
        float minY=46f*VerdictRatio*peak+24f*VerdictRatio;
        float maxY=area.y-48f*VerdictRatio*peak-24f*VerdictRatio;
        float x=area.x>=2f*marginX?Mathf.Clamp(center.x,marginX,area.x-marginX):area.x*.5f;
        float below=Diameter*.5f+(MouseRhythmPresentationUI.ReferenceBelowNoteGap+21f)*VerdictRatio;
        float y=maxY>=minY?Mathf.Clamp(center.y+below,minY,maxY):area.y*.5f;
        return new Vector2(x,y);
    }

    private void ShowVerdict(int index,string grade,double inputErrorMilliseconds)
    {
        if(index<0||index>=verdicts.Length||verdicts[index]==null)return;
        var verdict=verdicts[index];
        var timing=timings[index];
        verdictGrades[index]=grade;
        verdictStarted[index]=Time.unscaledTime;
        MouseRhythmPresentationUI.SetJudgementText(verdict,grade);
        bool showTiming=MouseModeChartPlayer.ShouldShowTimingDeviation(grade,inputErrorMilliseconds,SaveManager.FastLateDisplayEnabled);
        timing.text=showTiming?MouseModeChartPlayer.TimingDeviationLabel(inputErrorMilliseconds):"";
        if(showTiming)RuruConsoleUI.EnsureGlyphs(timing.font,timing.text);
        float width=Mathf.Max(210f,verdict.GetPreferredValues(grade).x+8f);
        if(showTiming)width=Mathf.Max(width,timing.GetPreferredValues(timing.text).x+8f);
        verdictOrigins[index]=FitVerdictOrigin(positions[index],field.rect.size,grade,width);
        verdictRoots[index].SetAsLastSibling();
        verdictRoots[index].gameObject.SetActive(true);
        timing.gameObject.SetActive(showTiming);
        ApplyVerdictFrame(index,0f);
        verdict.ForceMeshUpdate();
        if(showTiming)timing.ForceMeshUpdate();
    }

    private void ApplyVerdictFrame(int index,float elapsed)
    {
        string grade=verdictGrades[index];
        float progress=Mathf.Clamp01(elapsed/VerdictLifetime);
        float eased=1f-(1f-progress)*(1f-progress);
        Vector2 rise=Vector2.up*24f*eased;
        Vector2 origin=verdictOrigins[index];
        // Reproduce the same parent pop and rise, and the shared final
        // renderer cancels the rise as in actual gameplay.
        verdictRoots[index].anchoredPosition=new Vector2(origin.x,-origin.y)+rise*VerdictRatio;
        verdictRoots[index].localScale=Vector3.one*(VerdictRatio*MouseModeChartPlayer.JudgementLabelScale(grade,progress));
        MouseRhythmPresentationUI.ApplyJudgementMotion(verdictVisuals[index],verdictGroups[index],
            -rise,elapsed,MouseRhythmPresentationUI.ReferenceJudgementStartScale,
            MouseRhythmPresentationUI.ReferenceJudgementDuration);
    }

    private void UpdateVerdicts()
    {
        for(int i=0;i<verdicts.Length;i++)
        {
            if(verdictGrades[i]==null)continue;
            float elapsed=Time.unscaledTime-verdictStarted[i];
            if(elapsed>=VerdictLifetime)
            {
                verdictGrades[i]=null;
                verdictRoots[i].gameObject.SetActive(false);
                continue;
            }
            if(timings[i]!=null)timings[i].gameObject.SetActive(SaveManager.FastLateDisplayEnabled&&!string.IsNullOrEmpty(timings[i].text));
            ApplyVerdictFrame(i,Mathf.Max(0f,elapsed));
        }
    }

    private void ShowResult(NoteSoundManager.NoteJudgement grade,int index=-1,double inputErrorMilliseconds=double.NaN)
    {
        if(grade==NoteSoundManager.NoteJudgement.Miss){streak=0;combo.text="";}
        else {streak++;combo.text=streak.ToString();}
        // Empty taps retain their existing combo/audio penalty but, like
        // RegisterEmptyClick in gameplay, do not fabricate a judged note.
        ShowVerdict(index,grade.ToString().ToUpperInvariant(),inputErrorMilliseconds);
        MarkCompletion();
    }
    public void OnPointerDown(PointerEventData e)
    {
        if(!running||completedAt>=0d||owner==null||!owner.IsOpen||!Application.isFocused||AudioListener.pause||SceneLoadingTransition.IsLoading)return;
        if(e.button!=PointerEventData.InputButton.Left&&e.button!=PointerEventData.InputButton.Right)return;
        if(!RectTransformUtility.RectangleContainsScreenPoint(field,e.position,e.pressEventCamera))return;
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        float raw=PracticeTime();
        if(raw<0f||raw>=PracticePeriod)return;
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
        ShowResult(grade,index,(now-beats[index])*1000d);
        impactColors[index]=MouseModeChartPlayer.JudgementColor(grade.ToString().ToUpperInvariant());
        sound?.PlayJudgement(type,grade);
        SetVisible(index,false);
    }
    private void OnDestroy()
    {
        StopPractice();
        if(beatClip!=null)Destroy(beatClip);
        foreach(var sprite in new[]{disc,ring,square,approach})if(sprite!=null)Destroy(sprite);
        foreach(var tex in new[]{discTex,ringTex,squareTex,approachTex})if(tex!=null)Destroy(tex);
    }
}
