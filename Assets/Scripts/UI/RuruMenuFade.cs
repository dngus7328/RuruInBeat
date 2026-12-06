using System;
using UnityEngine;

// Fade a named surface without modifying layout, original tint, or sibling
// order. Immediate activation, short optional visual exit; no global scanner.
[DisallowMultipleComponent]
public sealed class RuruMenuFade : MonoBehaviour
{
    private CanvasGroup group;
    private float restAlpha=1f, from, target, duration, elapsed;
    private bool restInteractable, restRaycasts, running, closing;
    private Action afterClose;
    private RectTransform movingRect;
    private Vector2 restPosition;
    private float risePixels;
    public static float Ease(float t){t=Mathf.Clamp01(t);return t*t*(3f-2f*t);}

    private static RuruMenuFade Get(GameObject root)
    {
        var fade=root.GetComponent<RuruMenuFade>();
        if(fade==null)fade=root.AddComponent<RuruMenuFade>();
        return fade;
    }
    private void Prepare()
    {
        if(group==null)
        {
            group=GetComponent<CanvasGroup>();
            if(group==null)group=gameObject.AddComponent<CanvasGroup>();
        }
        if(!running)
        {
            restAlpha=group.alpha;
            restInteractable=group.interactable;
            restRaycasts=group.blocksRaycasts;
        }
    }
    public static bool IsClosing(GameObject root)
    {
        var fade=root!=null?root.GetComponent<RuruMenuFade>():null;
        return fade!=null&&fade.closing;
    }
    public static void Open(GameObject root)
    {
        if(root==null)return;
        root.SetActive(true);
        if(!Application.isPlaying)return;
        RuruMenuMotion.AttachTree(root.transform);
        if(!RuruMenuMotion.Effects)return;
        var fade=Get(root);
        if(fade.closing)return;
        fade.BeginIn(0f,.38f);
        // A modal's scrim remains full-screen; only its content rises.
        var prompt=root.transform.Find("Prompt") as RectTransform;
        if(prompt==null)prompt=root.transform.Find("PracticeSkipConfirm/Prompt") as RectTransform;
        if(prompt!=null)Reveal(prompt,1f,.38f,0f,18f);
    }
    // For real content changes: keep the new words legible throughout, and
    // never delay their assignment or replay an animation for a no-op.
    public static void Refresh(Component content,float minimum=.55f)
    {
        if(!Application.isPlaying||!RuruMenuMotion.Effects||content==null||
           !content.gameObject.activeInHierarchy)return;
        Reveal(content,minimum,.25f,0f);
    }
    // Explicitly registered menu elements; no gameplay/HUD or global scan.
    public static void Reveal(Component content,float minimum,float seconds,float delay,float rise=0f)
    {
        if(!Application.isPlaying||!RuruMenuMotion.Effects||content==null||
           !content.gameObject.activeInHierarchy)return;
        Get(content.gameObject).BeginIn(Mathf.Clamp01(minimum),Mathf.Max(.01f,seconds),Mathf.Max(0f,delay),rise);
    }
    private void BeginIn(float minimum,float seconds,float delay=0f,float rise=0f)
    {
        Prepare();
        if(closing)return;
        if(movingRect!=null) movingRect.anchoredPosition=restPosition;
        movingRect=null;risePixels=0f;
        from=Mathf.Min(group.alpha,restAlpha*minimum);
        target=restAlpha;
        duration=seconds;
        elapsed=-delay;running=true;
        group.alpha=from;
        if(rise!=0f&&transform is RectTransform rt)
        {
            movingRect=rt;restPosition=rt.anchoredPosition;risePixels=rise;
            rt.anchoredPosition=restPosition-Vector2.up*risePixels;
            // Disable only the temporarily displaced contents, not the
            // modal shield or the original hit regions after the entrance.
            group.interactable=false;
        }
    }
    public static void Close(GameObject root,Action completed=null)
    {
        if(root==null||!root.activeSelf){completed?.Invoke();return;}
        if(!Application.isPlaying||!RuruMenuMotion.Effects||!root.activeInHierarchy)
        {root.SetActive(false);completed?.Invoke();return;}
        var fade=Get(root);
        if(fade.closing)return;
        fade.Prepare();
        fade.closing=fade.running=true;
        fade.from=fade.group.alpha;
        fade.target=0f;
        fade.elapsed=0f;fade.duration=.24f;
        fade.afterClose=completed;
        // Prevent a second confirm/click while fading. Existing modal shield
        // remains in place until the callback restores the underlying menu.
        fade.group.interactable=false;
    }
    private void LateUpdate()
    {
        if(!running||group==null)return;
        elapsed+=Time.unscaledDeltaTime/1.30f;
        float t=RuruMenuMotion.Effects?Mathf.Clamp01(elapsed/Mathf.Max(.001f,duration)):1f;
        group.alpha=Mathf.Lerp(from,target,Ease(t));
        if(movingRect!=null)
        {
            float e=RuruMenuMotion.LandingProgress(t,.045f);
            movingRect.anchoredPosition=restPosition-Vector2.up*(risePixels*(1f-e));
        }
        if(t<1f)return;
        bool hide=closing;
        var callback=afterClose;
        Restore();
        if(hide){gameObject.SetActive(false);callback?.Invoke();}
    }
    private void Restore()
    {
        if(running&&group!=null)
        {group.alpha=restAlpha;group.interactable=restInteractable;group.blocksRaycasts=restRaycasts;}
        if(movingRect!=null)movingRect.anchoredPosition=restPosition;
        movingRect=null;risePixels=0f;
        running=closing=false;afterClose=null;
    }
    private void OnDisable(){Restore();}
}
