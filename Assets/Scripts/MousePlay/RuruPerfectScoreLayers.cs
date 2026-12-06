using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Uses standard TMP material + Unity UI clipping, not a custom text shader.
// All colors are real, opaque TMP faces. The same score glyph geometry is
// aligned three times: lavender, mint below a slanted stencil, and a narrow
// moving highlight. The original text stays responsible for score content.
[DisallowMultipleComponent]
public sealed class RuruPerfectScoreLayers : MonoBehaviour
{
    private TMP_Text source;
    private RectTransform sourceRect, painted, mintStencil, shineMask;
    private TMP_Text lavender, mint, shine;
    private Material lavenderMaterial,mintMaterial,shineMaterial;
    private Color ink, lavenderColor,mintColor;
    private float phase=-1f;
    private Vector2 lastSize;
    private string lastText;
    private float left,right,bottom,top,padding;
    private bool hasBounds;

    public void Initialize(TMP_Text label,Color border,Color upper,Color lower)
    {
        source=label;sourceRect=label.rectTransform;
        ink=border;lavenderColor=upper;mintColor=lower;
    }

    public static float SeamHeight(float normalizedX)
        =>.32f-.12f*(Mathf.Clamp01(normalizedX)-.5f);

    public static float SweepFront(float amount)
        =>Mathf.Lerp(-.12f,1.12f,Mathf.Clamp01(amount));

    private RectTransform MaskRect(string label,Transform parent,bool stencil)
    {
        var go=new GameObject(label,typeof(RectTransform));
        var rt=(RectTransform)go.transform;
        rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=Vector2.zero;
        rt.pivot=Vector2.zero;
        rt.localScale=Vector3.one;
        if(stencil)
        {
            var image=go.AddComponent<Image>();
            image.color=Color.white;
            image.raycastTarget=false;
            var mask=go.AddComponent<Mask>();
            mask.showMaskGraphic=false;
        }
        else go.AddComponent<RectMask2D>();
        return rt;
    }

    private TMP_Text CopyGlyphs(string label,RectTransform parent,Color face,out Material material)
    {
        // Construct a fresh TMP component; do not clone a hierarchy already
        // containing other masks or dynamic font submeshes.
        var go=new GameObject(label,typeof(RectTransform));
        var rt=(RectTransform)go.transform;rt.SetParent(parent,false);
        var text=go.AddComponent<TextMeshProUGUI>();
        text.font=source.font;
        material=new Material(source.fontMaterial){name=label+" (Result instance)"};
        if(material.HasProperty("_FaceColor"))material.SetColor("_FaceColor",Color.white);
        if(material.HasProperty("_OutlineColor"))material.SetColor("_OutlineColor",ink);
        if(material.HasProperty("_OutlineSoftness"))material.SetFloat("_OutlineSoftness",0f);
        if(material.HasProperty("_OutlineWidth"))material.SetFloat("_OutlineWidth",.18f);
        if(material.HasProperty("_FaceDilate"))material.SetFloat("_FaceDilate",0f);
        material.EnableKeyword("OUTLINE_ON");
        material.DisableKeyword("UNDERLAY_ON");
        material.DisableKeyword("UNDERLAY_INNER");
        material.DisableKeyword("GLOW_ON");
        text.fontSharedMaterial=material;
        text.color=face;text.enableVertexGradient=false;
        text.raycastTarget=false;text.maskable=true;
        text.fontStyle=source.fontStyle;text.fontWeight=source.fontWeight;
        text.alignment=source.alignment;text.characterSpacing=source.characterSpacing;
        text.wordSpacing=source.wordSpacing;text.lineSpacing=source.lineSpacing;
        text.margin=source.margin;text.richText=source.richText;
        text.overflowMode=source.overflowMode;
        text.enableWordWrapping=source.enableWordWrapping;
        text.enableKerning=source.enableKerning;
        text.extraPadding=source.extraPadding;
        text.UpdateMeshPadding();
        return text;
    }

    private void EnsureLayers()
    {
        if(painted!=null)return;
        painted=MaskRect("PerfectScorePaint",sourceRect,false);
        painted.anchorMin=painted.anchorMax=sourceRect.pivot;
        lavender=CopyGlyphs("LavenderFace",painted,lavenderColor,out lavenderMaterial);
        mintStencil=MaskRect("MintRankSeam",painted,true);
        mintStencil.pivot=new Vector2(.5f,1f);
        mint=CopyGlyphs("MintFace",mintStencil,mintColor,out mintMaterial);
        shineMask=MaskRect("PerfectScoreShine",sourceRect,false);
        shineMask.anchorMin=shineMask.anchorMax=sourceRect.pivot;
        shine=CopyGlyphs("ShineFace",shineMask,new Color32(255,249,255,255),out shineMaterial);
    }

    public void SetPhase(float value)
    {
        phase=value;
        if(source==null)return;
        if(value<0f)
        {
            if(painted!=null)painted.gameObject.SetActive(false);
            if(shineMask!=null)shineMask.gameObject.SetActive(false);
            hasBounds=false;return;
        }
        EnsureLayers();
        if(!hasBounds||lastSize!=sourceRect.rect.size||lastText!=source.text)
            RefreshGlyphBounds();
        ApplyMasks();
    }

    private void LateUpdate()
    {
        if(phase>=0f&&source!=null&&(!hasBounds||lastSize!=sourceRect.rect.size||lastText!=source.text))
            SetPhase(phase);
    }

    private void RefreshGlyphBounds()
    {
        source.ForceMeshUpdate(true);
        var info=source.textInfo;
        left=bottom=float.PositiveInfinity;
        right=top=float.NegativeInfinity;
        for(int i=0;i<info.characterCount;i++)
        {
            var c=info.characterInfo[i];
            if(!c.isVisible)continue;
            left=Mathf.Min(left,c.bottomLeft.x);right=Mathf.Max(right,c.topRight.x);
            bottom=Mathf.Min(bottom,c.bottomLeft.y);top=Mathf.Max(top,c.topRight.y);
        }
        hasBounds=right>left&&top>bottom;
        if(!hasBounds)return;
        lastSize=sourceRect.rect.size;lastText=source.text;
        padding=Mathf.Max(8f,(top-bottom)*.16f);
        foreach(var text in new[]{lavender,mint,shine})
        {
            // Use the original TMP's resolved font size, rather than
            // permitting each clipped copy to autosize independently.
            text.enableAutoSizing=false;text.fontSize=source.fontSize;
            text.text=lastText;
            text.rectTransform.pivot=sourceRect.pivot;
            text.rectTransform.sizeDelta=lastSize;
        }
    }

    private static void PlaceRect(RectTransform rect,Vector2 origin,Vector2 size)
    {
        rect.anchoredPosition=origin;
        rect.sizeDelta=size;
    }

    private void AlignGlyphs(TMP_Text label,RectTransform mask,Vector2 maskOrigin,Quaternion rotation)
    {
        var rt=label.rectTransform;
        rt.anchorMin=rt.anchorMax=mask.pivot;
        rt.pivot=sourceRect.pivot;
        rt.sizeDelta=lastSize;
        rt.localRotation=Quaternion.Inverse(rotation);
        rt.anchoredPosition=Quaternion.Inverse(rotation)*(-maskOrigin);
        rt.localScale=Vector3.one;
    }

    private void ApplyMasks()
    {
        if(!hasBounds)
        {
            painted.gameObject.SetActive(false);shineMask.gameObject.SetActive(false);return;
        }
        float width=right-left,height=top-bottom;
        float minX=left-padding,minY=bottom-padding,maxX=right+padding,maxY=top+padding;
        float front=phase>=1f?maxX:Mathf.Lerp(left,right,SweepFront(phase));
        // Mathf.Lerp clamps, so evaluate the intended overshoot explicitly.
        if(phase<1f)front=left+width*SweepFront(phase);
        float paintRight=Mathf.Clamp(front,minX,maxX);
        Vector2 origin=new Vector2(minX,minY);
        painted.gameObject.SetActive(paintRight>minX+.001f);
        PlaceRect(painted,origin,new Vector2(Mathf.Max(.001f,paintRight-minX),maxY-minY));
        AlignGlyphs(lavender,painted,origin,Quaternion.identity);

        // A stock Unity stencil clips the mint face below an oblique edge.
        // Counter-rotate the text so every digit still matches the base TMP.
        float angle=Mathf.Atan2(-.12f*height,width)*Mathf.Rad2Deg;
        var rotation=Quaternion.Euler(0f,0f,angle);
        Vector2 seam=new Vector2((left+right)*.5f,bottom+height*SeamHeight(.5f));
        mintStencil.localRotation=rotation;
        PlaceRect(mintStencil,seam-origin,new Vector2(width*2f+padding*4f,height*2f+padding*4f));
        AlignGlyphs(mint,mintStencil,seam,rotation);

        float shineHalf=width*.023f;
        float shineLeft=Mathf.Max(minX,front-shineHalf),shineRight=Mathf.Min(maxX,front+shineHalf);
        bool shining=phase<1f&&shineRight>shineLeft+.001f;
        shineMask.gameObject.SetActive(shining);
        if(shining)
        {
            var shineOrigin=new Vector2(shineLeft,minY);
            PlaceRect(shineMask,shineOrigin,new Vector2(shineRight-shineLeft,maxY-minY));
            AlignGlyphs(shine,shineMask,shineOrigin,Quaternion.identity);
        }
    }

    public void Release()
    {
        foreach(var material in new[]{lavenderMaterial,mintMaterial,shineMaterial})
        {
            if(material==null)continue;
            if(Application.isPlaying)Destroy(material);else DestroyImmediate(material);
        }
        lavenderMaterial=mintMaterial=shineMaterial=null;
    }
    private void OnDestroy(){Release();}
}
