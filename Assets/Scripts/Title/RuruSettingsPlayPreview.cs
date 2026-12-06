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
    private readonly int[] noteRounds=new int[4], resolvedRounds={-1,-1,-1,-1};
    private readonly float[] relativeBeats=new float[4];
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
    private TMP_Text combo,startPrompt;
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
    private double start, completedAt=-1d, readySince=-1d;
    private AudioSource beatVoice;
    private AudioClip beatClip;
    private bool warnedBeatAudio;
    private bool ownsMusicDuck;
    private int streak,comboRound,activeRound;
    private bool running,startRequested;
    // Same production travel baseline and ring scale; the note is scaled down
    // to fit the existing 467x542 practice area, not a full gameplay field.
    private const float Diameter=78f,Lead=1.75f,RingScale=3.3f;
    public const int PracticeBpm=120, PracticeSampleRate=48000;
    public const float BeatInterval=.5f;
    public const int CountInBeats=4,NotesPerRound=4,RestBeats=2;
    public const float CountInToneDuration=.075f;
    public const float CountInAudioEnd=(CountInBeats-1)*BeatInterval+CountInToneDuration;
    public const float InitialLeadIn=CountInBeats*BeatInterval;
    public const float PracticePeriod=(CountInBeats+NotesPerRound+RestBeats)*BeatInterval;
    public const float PracticeStartupDelay=.80f;
    private const float ScheduleLead=.25f;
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
        startPrompt=RuruConsoleUI.Text(field,"PracticeStartPrompt","클릭하여 연습 시작",.08f,.40f,.92f,.60f,32f,Color.white,TextAlignmentOptions.Center);
        startPrompt.raycastTarget=false;
        startPrompt.enableAutoSizing=true;
        startPrompt.fontSizeMin=20f;
        startPrompt.fontSizeMax=32f;
        RuruLocale.Bind(startPrompt,"클릭하여 연습 시작");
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
    // Each phrase starts with four audible metronome beats. The four
    // L/R/L/R note targets follow, then two silent rest positions.
    public static float PracticeNoteTime(int index)
        =>InitialLeadIn+ReferenceBeatTime(index);

    public static float ReferenceBeatTime(int index)
        =>index*BeatInterval;

    public static double PracticeNoteTimeForRound(int index,int round)
        =>PracticeNoteTime(index)+(double)round*PracticePeriod;

    public static int NextPracticeRound(int index,int currentRound,double elapsed,float offset,float window)
    {
        // A delayed frame may skip measures; jump on the original grid.
        double lastAcceptable=elapsed+offset-window-PracticeNoteTime(index);
        return Math.Max(currentRound+1,(int)Math.Ceiling(lastAcceptable/PracticePeriod));
    }

    public static bool IsPracticeInputPhase(double elapsed)
    {
        if(elapsed<0d||double.IsNaN(elapsed)||double.IsInfinity(elapsed))return false;
        double phase=elapsed-Math.Floor(elapsed/PracticePeriod)*PracticePeriod;
        return phase>=CountInAudioEnd&&phase<InitialLeadIn+NotesPerRound*BeatInterval;
    }

    public static float ReferenceGain(float master,float effects)
        =>Mathf.Clamp01(master)*Mathf.Clamp01(effects)*BeatGain;

    // Only the count-in is audible in this PCM loop. The four input
    // beats and two rest beats contain no reference sounds; actual hit
    // sounds still come from the existing judgement audio.
    public static float[] BuildReferenceSamples()
    {
        var pcm=new float[Mathf.RoundToInt(PracticePeriod*PracticeSampleRate)];
        for(int beat=0;beat<CountInBeats;beat++)
        {
            int onset=Mathf.RoundToInt(ReferenceBeatTime(beat)*PracticeSampleRate);
            int count=Mathf.RoundToInt(CountInToneDuration*PracticeSampleRate);
            const double frequency=523.25;
            for(int n=0;n<count;n++)
            {
                double seconds=n/(double)PracticeSampleRate;
                double attack=Math.Min(1d,seconds/.0015d);
                double tail=Math.Min(1d,(count-1-n)/(PracticeSampleRate*.008d));
                double envelope=attack*tail*Math.Exp(-seconds/.024d);
                double phase=2d*Math.PI*frequency*seconds;
                double wave=.80d*Math.Sin(phase)+.14d*Math.Sin(2d*phase)+.06d*Math.Sin(3d*phase);
                pcm[onset+n]=(float)(wave*envelope*.65d);
            }
        }
        return pcm;
    }

    private AudioSource CreateBeatVoice(string name,bool loop)
    {
        var go=new GameObject(name,typeof(AudioSource));
        go.transform.SetParent(transform,false);
        var voice=go.GetComponent<AudioSource>();
        voice.playOnAwake=false;
        voice.loop=loop;
        voice.spatialBlend=0f;
        voice.pitch=1f;
        // Keep the reference voice audible even when UI and hit sounds overlap.
        voice.priority=0;
        voice.dopplerLevel=0f;
        voice.volume=0f;
        return voice;
    }

    private void PrepareBeatAudio()
    {
        beatVoice=CreateBeatVoice("PracticeBeatReference",true);
        var pcm=BuildReferenceSamples();
        beatClip=AudioClip.Create("Practice_120BPM_4Count4Tap2Rest",pcm.Length,1,PracticeSampleRate,false);
        if(beatClip!=null&&beatClip.SetData(pcm,0))
        {
            beatVoice.clip=beatClip;
            if(beatClip.loadState==AudioDataLoadState.Unloaded)beatClip.LoadAudioData();
        }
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

    public static bool PracticeStartupReady(double now,double since,bool audioReady)
        =>audioReady&&since>=0d&&now>=since+PracticeStartupDelay;

    private bool RequestPracticeStart(double now)
    {
        if(running||startRequested)return false;
        startRequested=true;
        readySince=now;
        if(startPrompt!=null)startPrompt.gameObject.SetActive(false);
        SetMusicDuck(true);
        return true;
    }

    private bool Restart()
    {
        if(running)return true;
        if(!startRequested)return false;
        if(beatVoice==null||beatVoice.clip==null)
        {
            if(!warnedBeatAudio){warnedBeatAudio=true;Debug.LogError("[SettingsPreview] Beat reference unavailable.");}
            return false;
        }
        if(beatVoice.clip.loadState!=AudioDataLoadState.Loaded)return false;
        UpdateBeatVolume();
        SetMusicDuck(true);
        // Schedule once. The same fixed DSP origin determines the first
        // note and every following ten-beat phrase, regardless of input.
        start=AudioSettingsClock()+ScheduleLead;
        // This source was stopped when the previous session ended.
        // Do not issue redundant Stop calls when scheduling a new session.
        beatVoice.timeSamples=0;
        ResetCycle();
        beatVoice.PlayScheduled(start);
        running=true;
        return true;
    }

    private void ResetCycle(int round=0)
    {
        activeRound=round;
        completedAt=-1d;streak=0;comboRound=round;combo.text="";
        ClearVerdicts();
        for(int i=0;i<4;i++){noteRounds[i]=round;resolvedRounds[i]=round-1;resolved[i]=available[i]=false;flashed[i]=-100;SetVisible(i,false);bursts[i].enabled=false;}
    }

    private void SynchronizePhrase(double elapsed)
    {
        int round=(int)Math.Floor(elapsed/PracticePeriod);
        if(round!=activeRound)ResetCycle(round);
    }

    private double PracticeTime() => AudioSettingsClock()-start;
    private static double AudioSettingsClock()=>AudioSettings.dspTime;

    private void StopPractice()
    {
        readySince=-1d;
        startRequested=false;
        if(startPrompt!=null)startPrompt.gameObject.SetActive(true);
        if(running)foreach(var source in GetComponentsInChildren<AudioSource>(true))source.Stop();
        running=false;
        SetMusicDuck(false);
        ClearVerdicts();
        if(combo!=null)combo.text="";
        for(int i=0;i<4;i++)
        {
            if(bodies[i]!=null&&rings[i]!=null)SetVisible(i,false);
            if(bursts[i]!=null)bursts[i].enabled=false;
        }
    }

    private void OnDisable()=>StopPractice();
    private void OnApplicationFocus(bool focused){if(!focused)StopPractice();}
    private void OnApplicationPause(bool paused){if(paused)StopPractice();}

    private void Update()
    {
        if(owner==null||combo==null)return;
        if(!owner.IsOpen||!Application.isFocused||AudioListener.pause||SceneLoadingTransition.IsLoading)
        {StopPractice();return;}
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        float brightness=data!=null?Mathf.Clamp01(data.brightness/100f):1f;
        var bg=transform.parent.GetComponent<Image>();if(bg!=null)bg.color=new Color(brightness,brightness,brightness,1);
        if(!startRequested)return;
        if(!running)
        {
            // Only an explicit click inside the field requests a session.
            // Keep the original warm-up and single DSP scheduling lead.
            double now=AudioSettingsClock();
            bool audioReady=beatVoice!=null&&beatVoice.clip!=null&&
                beatVoice.clip.loadState==AudioDataLoadState.Loaded;
            if(!PracticeStartupReady(now,readySince,audioReady))return;
            if(!Restart())return;
        }
        UpdateBeatVolume();
        double elapsed=AudioSettingsClock()-start;
        // During the scheduling lead-in, no note or judgement is active.
        if(elapsed<0d)return;
        SynchronizePhrase(elapsed);
        float lead=MouseModeChartPlayer.ApproachTravelForSpeed(Lead,data!=null?data.noteSpeed:5f);
        float offset=(float)MouseModeChartPlayer.JudgeOffsetMillisecondsToSeconds(data!=null?data.judgeOffset:0);
        RefreshNoteClock(elapsed,offset,lead);
        bool inputPhase=IsPracticeInputPhase(elapsed);
        int order=0;
        float earliest=float.PositiveInfinity;
        for(int i=0;i<4;i++)if(available[i])earliest=Mathf.Min(earliest,relativeBeats[i]);
        for(int i=0;i<4;i++)
        {
            bool visible=available[i];SetVisible(i,visible);
            if(visible)
            {
                float pending=relativeBeats[i];
                // Slots recycle independently; time order is no longer array order.
                order=1;
                for(int j=0;j<4;j++)if(available[j]&&relativeBeats[j]<pending)order++;
                float remaining=Mathf.Clamp01(pending/lead);
                float visibility=MouseModeChartPlayer.RhythmPreviewVisibility(order,pending);
                bool current=pending==earliest;
                bodyGroups[i].alpha=visibility*MouseModeChartPlayer.RhythmBodyPriority(order,pending,current,false);
                float size=Diameter*1.04f*MouseModeChartPlayer.ApproachScaleAt(pending,0f,lead,RingScale);
                PlaceCentered(rings[i].rectTransform,positions[i],size);
                Color color=Color.Lerp(NoteColor(i),new Color(.97f,.96f,1f,1f),current?Mathf.Clamp01((.20f-pending)/.20f)*.48f:0f);
                color.a=.84f*MouseModeChartPlayer.ApproachVisibilityForOrder(order,remaining,current,false)*visibility;
                rings[i].color=color;
                targets[i].color=new Color(.97f,.96f,1f,MouseModeChartPlayer.HitGuideOpacityAt(pending,0f,lead,current));
            }
            float fade=(Time.unscaledTime-flashed[i])/.28f;
            bursts[i].enabled=inputPhase&&fade<1f&&fade>=0f&&(data==null||data.effectDisplay);
            if(bursts[i].enabled)
            {
                PlaceCentered(bursts[i].rectTransform,positions[i],Diameter*Mathf.Lerp(1f,1.65f,fade));
                Color impact=impactColors[i];impact.a=1f-fade;bursts[i].color=impact;
            }
        }
        float finishAlpha=completedAt<0d?1f:CompletionOpacity((float)(AudioSettingsClock()-completedAt));
        UpdateVerdicts();
        combo.color=new Color(1,1,1,(data!=null?data.comboOpacity:.25f)*finishAlpha);
        if(finishAlpha<=0f)combo.text="";
    }

    private void RefreshNoteClock(double elapsed,float offset,float lead)
    {
        // Keep exactly one live note per authored position. At very slow
        // note speed a new ring joins at its true current scale after the
        // preceding note at that position has cleared, never overlapping it.
        float window=MouseModeChartPlayer.DefaultGoodWindow;
        for(int i=0;i<4;i++)
        {
            double target=PracticeNoteTimeForRound(i,noteRounds[i]);
            if(!resolved[i]&&elapsed+offset>target+window)
            {
                ResolveSlot(i);
                ShowResult(NoteSoundManager.NoteJudgement.Miss,i);
            }
            if(resolved[i]&&elapsed>=target+.12d)
            {
                int next=NextPracticeRound(i,noteRounds[i],elapsed,offset,window);
                resolvedRounds[i]=Math.Max(resolvedRounds[i],next-1);
                noteRounds[i]=next;
                resolved[i]=false;
                target=PracticeNoteTimeForRound(i,next);
            }
            relativeBeats[i]=(float)(target-elapsed);
            // Never expose a note during any of the four count-in sounds
            // or the two-beat rest. The first note joins its existing ring
            // trajectory after the final tone tail; hit time is unchanged.
            double release=noteRounds[i]*PracticePeriod+CountInAudioEnd;
            available[i]=!resolved[i]&&IsPracticeInputPhase(elapsed)&&elapsed>=release&&relativeBeats[i]<=lead;
        }
    }

    private void ResolveSlot(int index)
    {
        resolved[index]=true;
        resolvedRounds[index]=noteRounds[index];
    }

    public static float CompletionOpacity(float secondsSinceFinish)
        =>1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((secondsSinceFinish-FinishHold)/FinishFade));

    private void MarkCompletion()
    {
        if(completedAt>=0d)return;
        for(int i=0;i<resolvedRounds.Length;i++)if(resolvedRounds[i]<comboRound)return;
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
        int round=index>=0?noteRounds[index]:comboRound;
        if(round>comboRound)
        {
            comboRound=round;completedAt=-1d;streak=0;combo.text="";
        }
        if(round==comboRound)
        {
            if(grade==NoteSoundManager.NoteJudgement.Miss){streak=0;combo.text="";}
            else {streak++;combo.text=streak.ToString();}
        }
        // An older note can finish after the next measure starts; it still
        // displays a verdict but must not reset the new measure's combo.
        ShowVerdict(index,grade.ToString().ToUpperInvariant(),inputErrorMilliseconds);
        MarkCompletion();
    }
    public void OnPointerDown(PointerEventData e)
    {
        if(owner==null||!owner.IsOpen||!Application.isFocused||AudioListener.pause||SceneLoadingTransition.IsLoading)return;
        if(e.button!=PointerEventData.InputButton.Left&&e.button!=PointerEventData.InputButton.Right)return;
        if(!RectTransformUtility.RectangleContainsScreenPoint(field,e.position,e.pressEventCamera))return;
        if(!running)
        {
            RequestPracticeStart(AudioSettingsClock());
            return; // Start click and repeated warm-up clicks never judge notes.
        }
        var data=SaveManager.Instance!=null?SaveManager.Instance.Data:null;
        double raw=PracticeTime();
        if(raw<0d)return;
        SynchronizePhrase(raw);
        if(!IsPracticeInputPhase(raw))return;
        float lead=MouseModeChartPlayer.ApproachTravelForSpeed(Lead,data!=null?data.noteSpeed:5f);
        float now=(float)MouseModeChartPlayer.JudgeOffsetMillisecondsToSeconds(data!=null?data.judgeOffset:0);
        RefreshNoteClock(raw,now,lead);
        bool isRight=e.button==PointerEventData.InputButton.Right;
        var type=isRight?NoteSoundManager.NoteSoundType.RightTap:NoteSoundManager.NoteSoundType.Normal;
        int index=FindTapIndex(now,isRight,relativeBeats,right,available,MouseModeChartPlayer.DefaultGoodWindow);
        if(index<0)
        {
            if(completedAt>=0d)return;
            ShowResult(NoteSoundManager.NoteJudgement.Miss);
            sound?.PlayJudgement(type,NoteSoundManager.NoteJudgement.Miss);
            return;
        }
        float distance=Mathf.Abs(now-relativeBeats[index]);
        var grade=distance<=MouseModeChartPlayer.DefaultPerfectWindow?NoteSoundManager.NoteJudgement.Perfect:
            distance<=MouseModeChartPlayer.DefaultGreatWindow?NoteSoundManager.NoteJudgement.Great:NoteSoundManager.NoteJudgement.Good;
        ResolveSlot(index);flashed[index]=Time.unscaledTime;
        ShowResult(grade,index,(now-relativeBeats[index])*1000d);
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
