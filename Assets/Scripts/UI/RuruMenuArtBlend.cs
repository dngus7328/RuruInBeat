using UnityEngine;
using UnityEngine.UI;

// Old jacket/backdrop is a temporary non-interactive child, never a clone
// of the surrounding UI. The selected sprite is assigned immediately.
[DisallowMultipleComponent]
public sealed class RuruMenuArtBlend : MonoBehaviour
{
    private Image source, previous;
    private float elapsed, originalAlpha;
    private bool blending;
    public static void Set(Image image,Sprite next,bool animate)
    {
        if(image==null||image.sprite==next)return;
        if(!Application.isPlaying||!animate||!RuruMenuMotion.Effects||
            !image.gameObject.activeInHierarchy||image.sprite==null||next==null)
        {
            var current=image.GetComponent<RuruMenuArtBlend>();
            if(current!=null)current.Finish();
            image.sprite=next;return;
        }
        var blend=image.GetComponent<RuruMenuArtBlend>();
        if(blend==null)blend=image.gameObject.AddComponent<RuruMenuArtBlend>();
        blend.Begin(image,next);
    }
    private void Begin(Image image,Sprite next)
    {
        Finish();
        source=image;
        originalAlpha=image.canvasRenderer.GetAlpha();
        if(previous==null)
        {
            var go=new GameObject("PreviousArtwork",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            go.layer=image.gameObject.layer;
            var r=(RectTransform)go.transform;
            r.SetParent(image.transform,false);r.SetAsFirstSibling();
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            previous=go.GetComponent<Image>();previous.raycastTarget=false;
        }
        previous.sprite=image.sprite;previous.color=image.color;
        previous.material=image.material;previous.type=image.type;
        previous.preserveAspect=image.preserveAspect;previous.maskable=image.maskable;
        previous.fillCenter=image.fillCenter;previous.fillAmount=image.fillAmount;
        previous.fillMethod=image.fillMethod;previous.fillOrigin=image.fillOrigin;
        previous.fillClockwise=image.fillClockwise;
        previous.gameObject.SetActive(true);
        previous.canvasRenderer.SetAlpha(originalAlpha);
        image.sprite=next;
        image.canvasRenderer.SetAlpha(0f);
        elapsed=0f;blending=true;
    }
    private void LateUpdate()
    {
        if(!blending)return;
        elapsed+=Time.unscaledDeltaTime;
        float t=RuruMenuMotion.Effects?RuruMenuFade.Ease(elapsed/.19f):1f;
        if(source!=null)source.canvasRenderer.SetAlpha(originalAlpha*t);
        if(previous!=null)previous.canvasRenderer.SetAlpha(originalAlpha*(1f-t));
        if(t>=1f)Finish();
    }
    private void Finish()
    {
        if(blending&&source!=null)source.canvasRenderer.SetAlpha(originalAlpha);
        if(previous!=null)previous.gameObject.SetActive(false);
        blending=false;
    }
    private void OnDisable(){Finish();}
}
