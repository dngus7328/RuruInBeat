using System.Collections.Generic;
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
    private bool digitsOnly;
    private RuruPerfectScoreMintMask mintMaskGraphic;
    private readonly List<Vector4> mintStrips=new List<Vector4>();

    public void Initialize(TMP_Text label,Color border,Color upper,Color lower)
    {
        source=label;sourceRect=label.rectTransform;
        ink=border;lavenderColor=upper;mintColor=lower;
        // The song selector reuses its label while browsing. Updating the
        // palette must recolor already-created faces, not just future copies.
        if(lavender!=null)lavender.color=upper;
        if(mint!=null)mint.color=lower;
    }

    // The song-selection record retains its original white BEST prefix and
    // typography. Only the actual score glyphs use the result renderer.
    public void InitializeDigits(TMP_Text label,Color border,Color upper,Color lower)
    {
        Initialize(label,border,upper,lower);
        digitsOnly=true;
    }

    public static bool IsRewardGlyph(char value,bool numericOnly)
        =>!numericOnly||char.IsDigit(value)||value==',';

    private static void HideNonNumericFaces(TMP_TextInfo info)
    {
        for(int i=0;i<info.characterCount;i++)
        {
            var c=info.characterInfo[i];
            if(!c.isVisible||IsRewardGlyph(c.character,true))continue;
            var colors=info.meshInfo[c.materialReferenceIndex].colors32;
            int v=c.vertexIndex;
            if(colors==null||v<0||v+3>=colors.Length)continue;
            for(int j=0;j<4;j++)colors[v+j].a=0;
        }
    }

    public static float SeamHeight(float normalizedX)
        =>.42f+.28f*(Mathf.Clamp01(normalizedX)-.5f);

    public static float SweepFront(float amount)
        =>Mathf.Lerp(-.12f,1.12f,Mathf.Clamp01(amount));

    private RectTransform MaskRect(string label,Transform parent,bool stencil)
    {
        // A custom MaskableGraphic must have its CanvasRenderer before
        // Graphic/Mask OnEnable registers with the surrounding canvas.
        // Configure while inactive so no callback sees a half-built mask.
        var go=stencil?new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer)):
            new GameObject(label,typeof(RectTransform));
        go.SetActive(false);
        var rt=(RectTransform)go.transform;
        rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=Vector2.zero;
        rt.pivot=Vector2.zero;
        rt.localScale=Vector3.one;
        if(stencil)
        {
            mintMaskGraphic=go.AddComponent<RuruPerfectScoreMintMask>();
            mintMaskGraphic.color=Color.white;
            mintMaskGraphic.raycastTarget=false;
            var mask=go.AddComponent<Mask>();
            mask.showMaskGraphic=false;
        }
        else go.AddComponent<RectMask2D>();
        go.SetActive(true);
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
        if(material.HasProperty("_OutlineWidth"))material.SetFloat("_OutlineWidth",0f);
        if(material.HasProperty("_FaceDilate"))material.SetFloat("_FaceDilate",0f);
        material.DisableKeyword("OUTLINE_ON");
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
        if(digitsOnly)text.OnPreRenderText+=HideNonNumericFaces;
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
        mintStencil.pivot=Vector2.zero;
        mint=CopyGlyphs("MintFace",mintStencil,mintColor,out mintMaterial);
        shineMask=MaskRect("PerfectScoreShine",sourceRect,false);
        shineMask.anchorMin=shineMask.anchorMax=sourceRect.pivot;
        shine=CopyGlyphs("ShineFace",shineMask,new Color32(255,249,255,255),out shineMaterial);
    }

    public void SetPhase(float value)
    {
        bool wasReward=phase>=0f;
        phase=value;
        if(source==null)return;
        if(wasReward!=(value>=0f))SetSourceOutline(value>=0f);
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

    // One dark silhouette beneath all opaque faces. Do not give each
    // clipped face its own outline; that produces muddy overlapping edges.
    private void SetSourceOutline(bool reward)
    {
        var material=source.fontMaterial;
        if(material==null)return;
        if(material.HasProperty("_FaceColor"))material.SetColor("_FaceColor",Color.white);
        if(material.HasProperty("_OutlineColor"))material.SetColor("_OutlineColor",ink);
        if(material.HasProperty("_OutlineSoftness"))material.SetFloat("_OutlineSoftness",0f);
        if(material.HasProperty("_OutlineWidth"))material.SetFloat("_OutlineWidth",reward?(digitsOnly?.18f:.24f):0f);
        if(material.HasProperty("_FaceDilate"))material.SetFloat("_FaceDilate",reward?.06f:0f);
        if(reward)material.EnableKeyword("OUTLINE_ON");else material.DisableKeyword("OUTLINE_ON");
        material.DisableKeyword("UNDERLAY_ON");
        material.DisableKeyword("UNDERLAY_INNER");
        material.DisableKeyword("GLOW_ON");
        source.UpdateMeshPadding();
        source.SetMaterialDirty();
    }

    public static Vector4 MintStrip(Rect glyph,float x0,float x1,bool comma)
    {
        if(comma)return new Vector4(x0,x1,glyph.yMax,glyph.yMax);
        return new Vector4(x0,x1,
            glyph.yMin+glyph.height*SeamHeight((x0-glyph.xMin)/Mathf.Max(.001f,glyph.width)),
            glyph.yMin+glyph.height*SeamHeight((x1-glyph.xMin)/Mathf.Max(.001f,glyph.width)));
    }

    private void BuildMintStrips(TMP_TextInfo info)
    {
        var glyphs=new List<Rect>();
        var commas=new List<bool>();
        for(int i=0;i<info.characterCount;i++)
        {
            var c=info.characterInfo[i];
            if(!c.isVisible||!IsRewardGlyph(c.character,digitsOnly))continue;
            float x0=c.bottomLeft.x,x1=c.topRight.x,y0=c.bottomLeft.y,y1=c.topRight.y;
            // The TMP quad includes SDF atlas padding. Recover the visible
            // glyph's metrics so descenders and padding cannot lower the seam.
            if(c.textElement!=null&&c.textElement.glyph!=null)
            {
                var metrics=c.textElement.glyph.metrics;
                float w=metrics.width*c.scale,h=metrics.height*c.scale;
                if(w>0f&&w<=x1-x0)
                {float p=(x1-x0-w)*.5f;x0+=p;x1-=p;}
                if(h>0f&&h<=y1-y0)
                {float p=(y1-y0-h)*.5f;y0+=p;y1-=p;}
            }
            if(x1<=x0||y1<=y0)continue;
            glyphs.Add(Rect.MinMaxRect(x0,y0,x1,y1));
            commas.Add(c.character==',');
        }
        mintStrips.Clear();
        for(int i=0;i<glyphs.Count;i++)
        {
            Rect g=glyphs[i];
            float x0=i==0?left-padding:(glyphs[i-1].xMax+g.xMin)*.5f;
            float x1=i==glyphs.Count-1?right+padding:(g.xMax+glyphs[i+1].xMin)*.5f;
            if(x1<=x0)continue;
            // Each digit has its own seam, independent of score length.
            // The comma is entirely mint, as in the previous rendered result.
            var strip=MintStrip(g,x0,x1,commas[i]);
            if(commas[i]){strip.z=top+padding;strip.w=top+padding;}
            mintStrips.Add(strip);
        }
        mintMaskGraphic.SetStrips(mintStrips,new Vector2(left-padding,bottom-padding));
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
            if(!c.isVisible||!IsRewardGlyph(c.character,digitsOnly))continue;
            left=Mathf.Min(left,c.bottomLeft.x);right=Mathf.Max(right,c.topRight.x);
            bottom=Mathf.Min(bottom,c.bottomLeft.y);top=Mathf.Max(top,c.topRight.y);
        }
        hasBounds=right>left&&top>bottom;
        if(!hasBounds)return;
        lastSize=sourceRect.rect.size;lastText=source.text;
        padding=Mathf.Max(8f,(top-bottom)*.16f);
        BuildMintStrips(info);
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

        // One stencil graphic, composed of per-glyph polygons. Its local
        // origin is the full score bounds, while the parent supplies the sweep.
        mintStencil.localRotation=Quaternion.identity;
        PlaceRect(mintStencil,Vector2.zero,new Vector2(maxX-minX,maxY-minY));
        AlignGlyphs(mint,mintStencil,origin,Quaternion.identity);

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
