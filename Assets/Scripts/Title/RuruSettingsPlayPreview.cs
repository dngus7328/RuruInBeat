using System;
using System.Collections;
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
    private TMP_Text combo;
    // One independent, non-interactive verdict per resolved note. These are
    // siblings of the notes so removing a note does not remove its feedback.
    private readonly TMP_Text[] verdicts=new TMP_Text[4],timings=new TMP_Text[4];
    private readonly RectTransform[] verdictRoots=new RectTransform[4];
    private readonly string[] verdictGrades=new string[4];
    private readonly Vector2[] verdictOrigins=new Vector2[4];
    private readonly float[] verdictStarted=new float[4];
    private Sprite disc,ring,square,approach;
    private Texture2D discTex,ringTex,squareTex,approachTex;
    private double start, completedAt=-1d;
    private float period=5.25f;
    private AudioClip analyzedClip;
    private Coroutine analysis;
    private float[] onsetEnvelope;
    private float envelopeStep;
    private bool analysisFailed;
    private AudioSource cycleMusic;
    private double cycleTrackStart;
    private int waitLoopSample=-1;
    private bool warnedNoGrid;
    private int streak;
    private bool running;
    // Same production travel baseline and ring scale; the note is scaled down
    // to fit the existing 467x542 practice area, not a full gameplay field.
    private const float Diameter=78f,Period=5.25f,Lead=1.75f,RingScale=3.3f;
    private const float FinishHold=.16f,FinishFade=.36f;
    // Match the production verdict's 104-unit note baseline and 320ms
    // animation. Scale only the geometry to the 78-unit practice notes.
    private const float VerdictRatio=Diameter/104f;
    private const float VerdictWidth=210f*VerdictRatio,VerdictHeight=56f*VerdictRatio;
    private const float TimingOffset=42f*VerdictRatio,TimingHeight=24f*VerdictRatio;
    private const float VerdictLifetime=.32f,VerdictFade=.18f,VerdictRise=24f*VerdictRatio;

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
    }
    private void CreateVerdictVisuals()
    {
        for(int i=0;i<verdicts.Length;i++)
        {
            // The animation container has no text component. The primary
            // verdict and timing readout are independent sibling graphics.
            var go=new GameObject("PracticeJudge_"+i,typeof(RectTransform));
            go.layer=field.gameObject.layer;
            var root=(RectTransform)go.transform;
            root.SetParent(field,false);
            root.anchorMin=root.anchorMax=new Vector2(0f,1f);
            root.pivot=new Vector2(.5f,.5f);
            root.sizeDelta=new Vector2(VerdictWidth,VerdictHeight);
            verdictRoots[i]=root;
            verdicts[i]=CreateVerdictText(root,"Verdict",30f,new Vector2(VerdictWidth,VerdictHeight),0f);
            timings[i]=CreateVerdictText(root,"InputTimingError",14f*VerdictRatio,
                new Vector2(196f*VerdictRatio,TimingHeight),-TimingOffset);
            root.gameObject.SetActive(false);
        }
    }

    private static TMP_Text CreateVerdictText(RectTransform parent,string name,float size,Vector2 dimensions,float y)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));
        go.layer=parent.gameObject.layer;
        var label=go.GetComponent<TextMeshProUGUI>();
        var rt=label.rectTransform;
        rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.sizeDelta=dimensions;
        rt.anchoredPosition=new Vector2(0f,y);
        label.font=RuruConsoleUI.Font();
        label.fontSize=size;
        label.fontStyle=FontStyles.Normal;
        label.fontWeight=FontWeight.Regular;
        label.alignment=TextAlignmentOptions.Center;
        label.margin=Vector4.zero;
        label.enableAutoSizing=false;
        label.enableWordWrapping=false;
        // Ordinary console captions inherit Ellipsis, which may suppress
        // a complete grade in a small fixed-height rect. The field mask
        // still limits all rendering to the existing practice area.
        label.overflowMode=TextOverflowModes.Overflow;
        label.raycastTarget=false;
        label.outlineColor=new Color32(26,23,41,191);
        label.outlineWidth=.12f;
        return label;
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
    private bool Restart()
    {
        // Keep the actual title music running. Read its sample clock, never
        // restart it or change its pitch to accommodate practice.
        var controller=owner!=null?owner.PreviewMusicOwner:null;
        var music=controller!=null?controller.PreviewMusic:null;
        var clip=music!=null?music.clip:null;
        if(clip!=analyzedClip)
        {
            if(analysis!=null)StopCoroutine(analysis);
            analysis=null;analyzedClip=clip;onsetEnvelope=null;analysisFailed=false;waitLoopSample=-1;warnedNoGrid=false;
        }
        if(clip!=null&&onsetEnvelope==null&&!analysisFailed)
        {
            if(analysis==null)analysis=StartCoroutine(AnalyzeMusic(clip));
            return false;
        }
        cycleMusic=null;
        period=Period;
        for(int i=0;i<beats.Length;i++)beats[i]=2.9f+.5f*i;
        if(clip!=null&&music.isPlaying&&onsetEnvelope!=null)
        {
            int sample=music.timeSamples;
            if(waitLoopSample>=0&&sample>=waitLoopSample)return false;
            waitLoopSample=-1;
            double trackTime=sample/(double)clip.frequency;
            int center=Mathf.RoundToInt((float)(trackTime/envelopeStep));
            if(TryEstimateBeatGrid(onsetEnvelope,envelopeStep,center,out float interval,out float phase))
            {
                double first=NextBeatAtOrAfter(trackTime+2.9d,phase,interval);
                double last=first+interval*(beats.Length-1);
                // Do not straddle the BGM loop with a guessed beat. Wait for
                // its next real sample cycle instead.
                if(last+.85d>=clip.length){waitLoopSample=sample;return false;}
                for(int i=0;i<beats.Length;i++)beats[i]=(float)(first-trackTime+interval*i);
                period=beats[beats.Length-1]+.85f;
                cycleMusic=music;cycleTrackStart=trackTime;
            }
            else if(!warnedNoGrid){warnedNoGrid=true;Debug.LogWarning("[SettingsPreview] No reliable local BGM beat grid; using free practice.");}
        }
        start=AudioSettingsClock();completedAt=-1d;streak=0;combo.text="";
        ClearVerdicts();
        for(int i=0;i<4;i++){resolved[i]=available[i]=false;flashed[i]=-100;SetVisible(i,false);bursts[i].enabled=false;}
        return true;
    }

    private float PracticeTime()
    {
        if(cycleMusic==null)return (float)(AudioSettingsClock()-start);
        if(!cycleMusic.isPlaying||cycleMusic.clip==null)return -1f;
        return (float)(cycleMusic.timeSamples/(double)cycleMusic.clip.frequency-cycleTrackStart);
    }

    private IEnumerator AnalyzeMusic(AudioClip clip)
    {
        // Yield between PCM blocks so opening settings does not hitch. The
        // imported title track uses Decompress On Load, allowing GetData.
        yield return null;
        if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
        while(clip.loadState==AudioDataLoadState.Loading)yield return null;
        if(clip.loadState!=AudioDataLoadState.Loaded||clip.samples<=0||clip.channels<=0)
        {analysisFailed=true;analysis=null;yield break;}
        int hop=Mathf.Max(1,Mathf.RoundToInt(clip.frequency*.01f));
        int block=hop*100;
        float[] samples=new float[block*clip.channels];
        float[] flux=new float[Mathf.CeilToInt(clip.samples/(float)hop)];
        float low=0f,previousEnergy=0f,previousBass=0f;
        float lowpass=1f-Mathf.Exp(-2f*Mathf.PI*160f/clip.frequency);
        for(int offset=0;offset<clip.samples;offset+=block)
        {
            if(!clip.GetData(samples,offset))
            {analysisFailed=true;analysis=null;Debug.LogWarning("[SettingsPreview] Title PCM unavailable; using unsynced practice.");yield break;}
            int count=Mathf.Min(block,clip.samples-offset);
            for(int k=0;k<count;k+=hop)
            {
                int n=Mathf.Min(hop,count-k);
                float energy=0f,bass=0f;
                for(int j=0;j<n;j++)
                {
                    int p=(k+j)*clip.channels;
                    float mono=0f;
                    for(int ch=0;ch<clip.channels;ch++){float x=samples[p+ch];energy+=Mathf.Abs(x);mono+=x;}
                    mono/=clip.channels;
                    low+=lowpass*(mono-low);bass+=Mathf.Abs(low);
                }
                float e=Mathf.Log(1f+20f*energy/(n*clip.channels));
                float b=Mathf.Log(1f+24f*bass/n);
                flux[(offset+k)/hop]=Mathf.Max(0f,e-previousEnergy)+1.4f*Mathf.Max(0f,b-previousBass);
                previousEnergy=e;previousBass=b;
            }
            yield return null;
        }
        envelopeStep=hop/(float)clip.frequency;
        onsetEnvelope=flux;analysis=null;
    }

    // Estimate a local beat grid from actual music transients rather than
    // hard-coding an unverified BPM. Re-fit each phrase to tolerate tempo drift.
    public static bool TryEstimateBeatGrid(float[] flux,float step,int center,out float interval,out float phase)
    {
        interval=phase=0f;
        if(flux==null||step<=0f||flux.Length<8f/step)return false;
        int lo=Mathf.Max(0,center-Mathf.RoundToInt(8f/step));
        int hi=Mathf.Min(flux.Length,Mathf.Max(lo+Mathf.RoundToInt(10f/step),center+Mathf.RoundToInt(18f/step)));
        if(hi-lo<8f/step)lo=Mathf.Max(0,hi-Mathf.RoundToInt(12f/step));
        int minLag=Mathf.CeilToInt(.31f/step),maxLag=Mathf.FloorToInt(.85f/step);
        if(minLag<1||hi-lo<maxLag*4)return false;
        float mean=0f;
        for(int i=lo;i<hi;i++)mean+=flux[i];
        mean/=(hi-lo);
        if(mean<.00001f)return false;
        float[] scores=new float[maxLag+2];
        int bestLag=0;float bestScore=float.NegativeInfinity;
        for(int lag=minLag-1;lag<=maxLag+1;lag++)
        {
            double cross=0,aa=0,bb=0;
            for(int i=lo+lag;i<hi;i++)
            {
                float a=flux[i]-mean,b=flux[i-lag]-mean;
                cross+=a*b;aa+=a*a;bb+=b*b;
            }
            scores[lag]=(float)(cross/Math.Max(1e-10,Math.Sqrt(aa*bb)));
            if(lag<minLag||lag>maxLag)continue;
            float score=scores[lag]-.035f*Mathf.Abs(lag*step-.50f)/.35f;
            if(score>bestScore){bestScore=score;bestLag=lag;}
        }
        if(bestLag==0||scores[bestLag]<.12f)return false;
        float left=scores[bestLag-1],mid=scores[bestLag],rightScore=scores[bestLag+1];
        float denominator=left-2f*mid+rightScore;
        float fraction=Mathf.Abs(denominator)>1e-5f?Mathf.Clamp(.5f*(left-rightScore)/denominator,-.5f,.5f):0f;
        float lagFrames=bestLag+fraction;
        float bestPhase=0f,bestPhaseScore=-1f;
        for(float p=0f;p<lagFrames;p+=.25f)
        {
            float sum=0f;
            for(int i=lo;i<hi;i++)
            {
                float distance=Mathf.Abs(Mathf.Repeat(i-lo-p+lagFrames*.5f,lagFrames)-lagFrames*.5f);
                if(distance<3f)sum+=flux[i]*(1f-distance/3f);
            }
            if(sum>bestPhaseScore){bestPhaseScore=sum;bestPhase=p;}
        }
        interval=lagFrames*step;phase=(lo+bestPhase)*step;
        return true;
    }

    public static double NextBeatAtOrAfter(double earliest,double phase,double interval)
        =>interval>0d?phase+Math.Ceiling((earliest-phase)/interval-1e-8d)*interval:earliest;
    private static double AudioSettingsClock()=>AudioSettings.dspTime;
    private void StopPractice()
    {
        if(running)foreach(var source in GetComponentsInChildren<AudioSource>(true))source.Stop();
        running=false;
        ClearVerdicts();
        if(combo!=null)combo.text="";
    }
    private void OnDisable()
    {
        StopPractice();
        if(analysis!=null){StopCoroutine(analysis);analysis=null;}
        waitLoopSample=-1;
    }
    private void Update()
    {
        if(owner==null||combo==null)return;
        if(!owner.IsOpen||!Application.isFocused||AudioListener.pause||SceneLoadingTransition.IsLoading)
        {StopPractice();for(int i=0;i<4;i++){SetVisible(i,false);bursts[i].enabled=false;}return;}
        if(!running){if(!Restart())return;running=true;}
        float now=PracticeTime();
        if(now<-.001f){StopPractice();for(int i=0;i<4;i++){SetVisible(i,false);bursts[i].enabled=false;}return;}
        if(now>=period&&completedAt>=0d&&AudioSettingsClock()-completedAt>=FinishHold+FinishFade)
        {
            if(!Restart()){StopPractice();return;}
            now=0f;
        }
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

    // Coordinates are top-left practice pixels. As in ShowFeedback in the
    // chart player, the verdict is centred below the actual judged note.
    // Reserve the peak pop and timing readout within the existing mask.
    public static Vector2 VerdictOrigin(Vector2 center,Vector2 area,string grade)
    {
        float peak=MouseModeChartPlayer.JudgementLabelImpact(grade);
        float marginX=VerdictWidth*.5f*peak;
        float minY=VerdictRise+VerdictHeight*.5f*peak;
        float maxY=area.y-(TimingOffset+TimingHeight*.5f)*peak;
        float x=area.x>=2f*marginX?Mathf.Clamp(center.x,marginX,area.x-marginX):area.x*.5f;
        float y=maxY>=minY?Mathf.Clamp(center.y+Diameter*.5f+18f*VerdictRatio+VerdictHeight*.5f,minY,maxY):area.y*.5f;
        return new Vector2(x,y);
    }

    private void ShowVerdict(int index,string grade,double inputErrorMilliseconds)
    {
        if(index<0||index>=verdicts.Length||verdicts[index]==null)return;
        var verdict=verdicts[index];
        var timing=timings[index];
        verdictGrades[index]=grade;
        verdictStarted[index]=Time.unscaledTime;
        verdictOrigins[index]=VerdictOrigin(positions[index],field.rect.size,grade);
        RuruConsoleUI.EnsureGlyphs(verdict.font,grade);
        verdict.text=grade;
        verdict.fontSize=Mathf.Round(25f*(grade=="PERFECT"?40f/26f:grade=="GREAT"?36f/26f:grade=="GOOD"?32f/26f:34f/26f)*VerdictRatio);
        verdict.color=MouseModeChartPlayer.JudgementColor(grade);
        bool showTiming=grade!="MISS"&&!double.IsNaN(inputErrorMilliseconds)&&!double.IsInfinity(inputErrorMilliseconds)&&Math.Abs(inputErrorMilliseconds)>=15d;
        timing.text=showTiming?MouseModeChartPlayer.TimingDeviationLabel(inputErrorMilliseconds):"";
        if(showTiming)RuruConsoleUI.EnsureGlyphs(timing.font,timing.text);
        timing.color=new Color(.82f,.78f,.86f,.93f);
        verdictRoots[index].SetAsLastSibling();
        verdictRoots[index].gameObject.SetActive(true);
        timing.gameObject.SetActive(showTiming);
        ApplyVerdictFrame(index,0f);
        verdict.ForceMeshUpdate();
        if(showTiming)timing.ForceMeshUpdate();
    }

    private void ApplyVerdictFrame(int index,float elapsed)
    {
        var verdict=verdicts[index];
        string grade=verdictGrades[index];
        float progress=Mathf.Clamp01(elapsed/VerdictLifetime);
        float eased=1f-(1f-progress)*(1f-progress);
        Vector2 origin=verdictOrigins[index];
        verdictRoots[index].anchoredPosition=new Vector2(origin.x,-origin.y+VerdictRise*eased);
        verdictRoots[index].localScale=Vector3.one*MouseModeChartPlayer.JudgementLabelScale(grade,progress);
        Color tint=MouseModeChartPlayer.JudgementColor(grade);
        tint.a=1f-Mathf.Clamp01((elapsed-(VerdictLifetime-VerdictFade))/VerdictFade);
        verdict.color=tint;
        timings[index].color=new Color(.82f,.78f,.86f,(1f-progress)*.93f);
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
        if(raw<0f||raw>=period)return;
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
        foreach(var sprite in new[]{disc,ring,square,approach})if(sprite!=null)Destroy(sprite);
        foreach(var tex in new[]{discTex,ringTex,squareTex,approachTex})if(tex!=null)Destroy(tex);
    }
}
