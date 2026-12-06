using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TitleIntroAnimation : MonoBehaviour
{
    [Header("´ë»ó")]
    [SerializeField] private CanvasGroup logoGroup;
    [SerializeField] private RectTransform logoRect;

    [SerializeField] private CanvasGroup startGroup;
    [SerializeField] private RectTransform startRect;

    [SerializeField] private CanvasGroup settingsGroup;
    [SerializeField] private RectTransform settingsRect;

    [SerializeField] private CanvasGroup exitGroup;
    [SerializeField] private RectTransform exitRect;

    [Header("¿¬Ãâ")]
    [SerializeField] private float logoMoveDistance = 20f;
    [SerializeField] private float buttonMoveDistance = 18f;

    [SerializeField] private float logoDuration = 0.25f;
    [SerializeField] private float buttonDuration = 0.45f;

    [SerializeField] private float buttonInterval = 0.24f;

    [Header("Title menu layout (reference canvas pixels)")]
    [SerializeField, Min(0f)] private float menuTopGapAdjustment = 0f;
    [SerializeField, Min(1f)] private float menuRowSpacing = 156f;

    [Header("ÀÔ·Â")]
    [SerializeField] private TitleMenuController menuController;

    private const float LogoFloatAmplitude=8f;
    private const float LogoFloatPeriod=2.4f;
    private float logoFloatElapsed;
    private bool introComplete;
    private AudioSource revealVoice;
    private AudioClip[] revealClips;
    private int revealPlayedMask;
    public const int ButtonRevealSampleRate=48000;
    public const float ButtonRevealDuration=.085f;
    private Vector2 logoTargetPosition;
    private Vector2 startTargetPosition;
    private Vector2 settingsTargetPosition;
    private Vector2 exitTargetPosition;

    // Restore the supplied frame in both the authored and older local scene.
    public static Image EnsureTitleFrame(RectTransform logo)
    {
        if(logo==null||logo.parent==null)return null;
        var parent=logo.parent;
        var background=parent.Find("Background");
        if(background==null)return null;
        var frame=parent.Find("TitleFrame");
        var image=frame!=null?frame.GetComponent<Image>():null;
        var sprite=Resources.Load<Sprite>("RuruArt/UI/Ruru_Title_Frame");
        if(sprite==null)
        {
            if(image!=null&&image.sprite==null)image.enabled=false;
            Debug.LogError("[TitleFrame] Missing RuruArt/UI/Ruru_Title_Frame sprite.");
            return image;
        }
        if(frame==null)
        {
            var go=new GameObject("TitleFrame",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            go.layer=parent.gameObject.layer;
            go.transform.SetParent(parent,false);
            frame=go.transform;
        }
        image=frame.GetComponent<Image>();
        if(image==null)image=frame.gameObject.AddComponent<Image>();
        var rt=image.rectTransform;
        rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
        rt.pivot=new Vector2(.5f,.5f);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        rt.localRotation=Quaternion.identity;rt.localScale=Vector3.one;
        image.sprite=sprite;image.overrideSprite=null;
        image.type=Image.Type.Simple;image.preserveAspect=false;
        image.material=null;image.color=Color.white;image.raycastTarget=false;
        image.canvasRenderer.SetAlpha(1f);
        image.enabled=true;frame.gameObject.SetActive(true);
        int bgIndex=background.GetSiblingIndex();
        frame.SetSiblingIndex(frame.GetSiblingIndex()<bgIndex?bgIndex:bgIndex+1);
        return image;
    }

    private void Awake()
    {
        EnsureTitleFrame(logoRect);
        PrepareRevealAudio();
        logoTargetPosition = logoRect.anchoredPosition;
        startTargetPosition = startRect.anchoredPosition;
        settingsTargetPosition = settingsRect.anchoredPosition;
        exitTargetPosition = exitRect.anchoredPosition;

        // Adjust only the existing menu rows, leaving their horizontal positions,
        // the logo, background, hierarchy and scene serialization untouched.
        if (startRect.parent == settingsRect.parent && startRect.parent == exitRect.parent &&
            startRect.anchorMin == settingsRect.anchorMin && startRect.anchorMax == settingsRect.anchorMax &&
            startRect.anchorMin == exitRect.anchorMin && startRect.anchorMax == exitRect.anchorMax)
        {
            startTargetPosition.y -= menuTopGapAdjustment;
            // Keep enough space for the active plate, its upper-right burst,
            // and the next row's hitbox even in an older serialized scene.
            float spacing = Mathf.Max(156f, menuRowSpacing);
            settingsTargetPosition.y = startTargetPosition.y - spacing;
            exitTargetPosition.y = settingsTargetPosition.y - spacing;
        }

        PrepareElement(
            logoGroup,
            logoRect,
            logoTargetPosition + Vector2.down * logoMoveDistance
        );

        PrepareElement(
            startGroup,
            startRect,
            startTargetPosition + Vector2.right * buttonMoveDistance
        );

        PrepareElement(
            settingsGroup,
            settingsRect,
            settingsTargetPosition + Vector2.right * buttonMoveDistance
        );

        PrepareElement(
            exitGroup,
            exitRect,
            exitTargetPosition + Vector2.right * buttonMoveDistance
        );

        if (menuController != null)
        {
            menuController.SetTitleIntroComplete(false);
            menuController.SetInputEnabled(false);
        }
    }

    private void Start()
    {
        StartCoroutine(PlayIntro());
    }

    private IEnumerator PlayIntro()
    {
        bool returning=SceneLoadingTransition.IsLoading;
        while(SceneLoadingTransition.IsLoading&&!SceneLoadingTransition.IsRevealing)
            yield return null;
        if(returning)
        {
            // A moving matte can completely hide the title row animation.
            // Start its clock only once the actual screen is fully revealed.
            while(SceneLoadingTransition.IsLoading)yield return null;
            yield return ReturningIntro();
            yield break;
        }
        yield return AnimateElement(
            logoGroup,
            logoRect,
            logoTargetPosition,
            logoDuration
        );

        yield return AnimateElement(
            startGroup,
            startRect,
            startTargetPosition,
            buttonDuration
        );
        PlayButtonReveal(0);

        if(RuruMenuMotion.Effects)yield return new WaitForSecondsRealtime(buttonInterval*1.15f);

        yield return AnimateElement(
            settingsGroup,
            settingsRect,
            settingsTargetPosition,
            buttonDuration
        );
        if(RuruMenuMotion.Effects)PlayButtonReveal(1);

        if(RuruMenuMotion.Effects)yield return new WaitForSecondsRealtime(buttonInterval*1.15f);

        yield return AnimateElement(
            exitGroup,
            exitRect,
            exitTargetPosition,
            buttonDuration
        );
        if(RuruMenuMotion.Effects)PlayButtonReveal(2);
        if(RuruMenuMotion.Effects)yield return new WaitForSecondsRealtime(.16f);

        if (menuController != null)
        {
            menuController.SetInputEnabled(true);
            menuController.SelectStartButton();
        }
        CompleteIntro();
    }

    private IEnumerator ReturningIntro()
    {
        var groups=new[]{logoGroup,startGroup,settingsGroup,exitGroup};
        var rects=new[]{logoRect,startRect,settingsRect,exitRect};
        var ends=new[]{logoTargetPosition,startTargetPosition,settingsTargetPosition,exitTargetPosition};
        var starts=new[]{ends[0]+Vector2.down*logoMoveDistance,
            ends[1]+Vector2.right*buttonMoveDistance,
            ends[2]+Vector2.right*buttonMoveDistance,
            ends[3]+Vector2.right*buttonMoveDistance};
        for(int i=0;i<rects.Length;i++)PrepareElement(groups[i],rects[i],starts[i]);
        var save=SaveManager.Instance;
        bool effects=save==null||save.Data==null||save.Data.effectDisplay;
        float duration=effects?.66f:0f;
        float elapsed=0f;
        while(elapsed<duration)
        {
            if(!Application.isFocused){yield return null;continue;}
            for(int i=0;i<groups.Length;i++)
            {
                float t=ReturnElementProgress(elapsed,i-1,effects);
                groups[i].alpha=t;
                float begin=effects&&i>0?.04f+(i-1)*.15f:0f;
                float pose=effects?RuruMenuMotion.LandingProgress((elapsed-begin)/.30f,.025f):t;
                rects[i].anchoredPosition=Vector2.LerpUnclamped(starts[i],ends[i],pose);
            }
            PlayReturnLandings(elapsed,effects);
            yield return null;
            if(Application.isFocused)elapsed+=Time.unscaledDeltaTime/1.30f;
        }
        for(int i=0;i<groups.Length;i++)
        {
            rects[i].anchoredPosition=ends[i];
            groups[i].alpha=1f;
            groups[i].interactable=true;
            groups[i].blocksRaycasts=true;
        }
        PlayReturnLandings(duration,effects);
        while(SceneLoadingTransition.IsLoading)yield return null;
        if(effects)yield return new WaitForSecondsRealtime(.10f);
        if(menuController!=null)
        {
            menuController.SetInputEnabled(true);
            menuController.SelectStartButton();
        }
        CompleteIntro();
    }

    public static float ReturnElementProgress(float elapsed,int row,bool effects)
    {
        float start=effects&&row>=0?.04f+row*.15f:0f;
        float t=Mathf.Clamp01((elapsed-start)/(effects?.30f:.12f));
        return 1f-Mathf.Pow(1f-t,3f);
    }

    private void PlayReturnLandings(float elapsed,bool effects)
    {
        if(!effects||SceneLoadingTransition.IsLoading||!Application.isFocused)return;
        int latest=-1;
        for(int row=0;row<3;row++)
        {
            if((revealPlayedMask&(1<<row))!=0||elapsed+.00001f<.34f+row*.15f)continue;
            if(latest>=0)revealPlayedMask|=1<<latest;
            latest=row;
        }
        if(latest>=0)PlayButtonReveal(latest);
    }

    // Low damped body and filtered mechanical contact, no rising melody.
    public static float[] BuildButtonRevealSamples(int row)
    {
        row=Mathf.Clamp(row,0,2);
        int count=Mathf.RoundToInt(ButtonRevealSampleRate*ButtonRevealDuration);
        var pcm=new float[count];
        float low=0f,contact=0f,peak=0f;
        uint seed=0x51A34D21u+(uint)row*1237u;
        for(int n=0;n<count;n++)
        {
            float t=n/(float)ButtonRevealSampleRate;
            seed=unchecked(seed*1664525u+1013904223u);
            float noise=((seed>>8)/16777215f)*2f-1f;
            low+=.055f*(noise-low);
            contact+=.19f*(noise-contact);
            float phase=2f*Mathf.PI*(145f*t+.35f*(1f-Mathf.Exp(-t/.010f)));
            float body=.70f*Mathf.Sin(phase)*Mathf.Exp(-t/.017f);
            float wood=.15f*Mathf.Sin(2f*Mathf.PI*290f*t)*Mathf.Exp(-t/.010f);
            float texture=(.95f*low+.22f*(contact-low))*Mathf.Exp(-t/.007f);
            float edge=Mathf.Clamp01(t/.0015f)*Mathf.Clamp01((count-1-n)/(ButtonRevealSampleRate*.012f));
            pcm[n]=(body+wood+texture)*edge;
            peak=Mathf.Max(peak,Mathf.Abs(pcm[n]));
        }
        if(peak>0f)for(int n=0;n<count;n++)pcm[n]*=.68f/peak;
        return pcm;
    }

    private void PrepareRevealAudio()
    {
        revealVoice=gameObject.AddComponent<AudioSource>();
        revealVoice.playOnAwake=false;
        revealVoice.loop=false;
        revealVoice.spatialBlend=0f;
        revealVoice.priority=100;
        revealVoice.ignoreListenerPause=true;
        revealClips=new AudioClip[3];
        for(int row=0;row<3;row++)
        {
            float[] pcm=BuildButtonRevealSamples(row);
            var clip=AudioClip.Create("TitleButtonReveal_"+row,pcm.Length,1,ButtonRevealSampleRate,false);
            if(clip.SetData(pcm,0))revealClips[row]=clip;
            else Destroy(clip);
        }
    }

    private void PlayButtonReveal(int row)
    {
        int bit=1<<row;
        if((revealPlayedMask&bit)!=0)return;
        revealPlayedMask|=bit;
        if(!RuruMenuMotion.Effects||SceneLoadingTransition.IsLoading||
            !Application.isFocused||revealVoice==null||revealClips==null||revealClips[row]==null)return;
        var save=SaveManager.Instance;
        float master=save!=null&&save.Data!=null?save.Data.masterVolume:1f;
        float sfx=save!=null&&save.Data!=null?save.Data.sfxVolume:1f;
        float gain=RuruSfx.MixGain(master,sfx,.46f);
        if(gain>0f)revealVoice.PlayOneShot(revealClips[row],gain);
    }

    private void OnApplicationFocus(bool focused)
    {
        if(!focused&&revealVoice!=null)revealVoice.Stop();
    }

    private void OnDisable()
    {
        if(revealVoice!=null)revealVoice.Stop();
    }

    private void OnDestroy()
    {
        if(revealVoice!=null)revealVoice.Stop();
        if(revealClips!=null)
            foreach(var clip in revealClips)if(clip!=null)Destroy(clip);
    }

    private void CompleteIntro()
    {
        // Both entry routes reach this only after every menu group has
        // alpha 1 and its authored target position; return also waits for reveal.
        introComplete=true;
        if(menuController!=null)menuController.SetTitleIntroComplete(true);
    }

    public static float LogoFloatOffset(float elapsed)
        =>LogoFloatAmplitude*Mathf.Sin(elapsed*2f*Mathf.PI/LogoFloatPeriod);

    private void LateUpdate()
    {
        if(!introComplete||logoRect==null)return;
        var save=SaveManager.Instance;
        bool effects=save==null||save.Data==null||save.Data.effectDisplay;
        if(!effects)
        {
            logoFloatElapsed=0f;
            logoRect.anchoredPosition=logoTargetPosition;
            return;
        }
        if(!Application.isFocused||SceneLoadingTransition.IsLoading||
            (menuController!=null&&!menuController.CanFloatLogo))return;
        logoFloatElapsed=Mathf.Repeat(logoFloatElapsed+Time.unscaledDeltaTime,LogoFloatPeriod);
        logoRect.anchoredPosition=logoTargetPosition+Vector2.up*LogoFloatOffset(logoFloatElapsed);
    }

    private void PrepareElement(
        CanvasGroup group,
        RectTransform rect,
        Vector2 startPosition
    )
    {
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        rect.anchoredPosition = startPosition;
    }

    private IEnumerator AnimateElement(
        CanvasGroup group,
        RectTransform rect,
        Vector2 targetPosition,
        float duration
    )
    {
        Vector2 startPosition = rect.anchoredPosition;

        float timer = 0f;
        float seconds=RuruMenuMotion.Effects?Mathf.Max(0f,duration*1.18f):0f;

        while (timer < seconds)
        {
            timer += Time.unscaledDeltaTime;
            float t=Mathf.Clamp01(timer/seconds);
            float pose=RuruMenuMotion.LandingProgress(t,rect==logoRect?.025f:.04f);
            rect.anchoredPosition=Vector2.LerpUnclamped(startPosition,targetPosition,pose);
            group.alpha=1f-Mathf.Pow(1f-t,3f);
            yield return null;
        }

        rect.anchoredPosition = targetPosition;
        group.alpha = 1f;

        group.interactable = true;
        group.blocksRaycasts = true;
    }
}