using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Opaque, resolution-independent transition matte. Two visual
/// planes (a shaded surface and a colored leading edge). Geometry is shared
/// with EditMode coverage tests.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruTransitionMatte : MaskableGraphic
{
    public const int Record = 0, EnterPlay = 1, Retry = 2, Story = 3, ReturnSongs = 4;
    private readonly List<Vector2> positions = new List<Vector2>(1600);
    private readonly List<int> accents = new List<int>(1600);
    private readonly List<Vector2> polygon = new List<Vector2>(8);
    private readonly List<Vector2> scratch = new List<Vector2>(8);
    private bool fixedPlate;
    public static readonly Color32 SinglePlateInk=new Color32(36,25,50,255);
    private float coverage;
    private int profile, direction = 1;
    private bool revealing, showAccent;
    private Vector2 origin = new Vector2(.5f,.5f);

    public void SetState(int style, float amount, int travelDirection,
        bool opening, bool accent, Vector2 clickOrigin)
    {
        profile = style;
        coverage = Mathf.Clamp01(amount);
        direction = travelDirection < 0 ? -1 : 1;
        revealing = opening;
        showAccent = accent;
        origin = new Vector2(Mathf.Clamp01(clickOrigin.x),Mathf.Clamp01(clickOrigin.y));
        SetVerticesDirty();
    }

    public void ConfigureSinglePlate()
    {
        fixedPlate=true;
        SetVerticesDirty();
    }

    // Exact vector bands of the reviewed Wipe_Plate.svg; a single graphic,
    // 28 vertices, no texture, no per-frame mesh recreation during travel.
    private static void PlateBand(VertexHelper vh,Rect rect,float left,float right,Color32 tint)
    {
        int i=vh.currentVertCount;
        AddPlateVertex(vh,rect,left-350f,0f,tint);
        AddPlateVertex(vh,rect,right-350f,0f,tint);
        AddPlateVertex(vh,rect,right,1f,tint);
        AddPlateVertex(vh,rect,left,1f,tint);
        vh.AddTriangle(i,i+1,i+2);
        vh.AddTriangle(i,i+2,i+3);
    }

    private static void AddPlateVertex(VertexHelper vh,Rect rect,float x,float y,Color32 tint)
    {
        UIVertex v=UIVertex.simpleVert;
        v.position=new Vector3(rect.xMin+rect.width*x/2950f,rect.yMin+rect.height*y,0f);
        v.color=tint;
        vh.AddVert(v);
    }

    private static void BuildSinglePlate(VertexHelper vh,Rect rect)
    {
        Color32 lavender=new Color32(194,151,231,255);
        Color32 pink=new Color32(244,72,157,255);
        Color32 cream=new Color32(252,242,239,255);
        PlateBand(vh,rect,350f,365f,lavender);
        PlateBand(vh,rect,365f,413f,pink);
        PlateBand(vh,rect,413f,423f,cream);
        PlateBand(vh,rect,423f,2867f,SinglePlateInk);
        PlateBand(vh,rect,2867f,2877f,cream);
        PlateBand(vh,rect,2877f,2925f,pink);
        PlateBand(vh,rect,2925f,2950f,lavender);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        if (rect.width <= 0f || rect.height <= 0f) return;
        if(fixedPlate){BuildSinglePlate(vh,rect);return;}
        BuildGeometry(profile, coverage, rect.width / rect.height,
            direction, revealing, showAccent, origin, positions, accents);
        Color32 main = color;
        for (int i = 0; i < positions.Count; i += 3)
        {
            // Clip before evaluating the palette: off-screen vertices must
            // not distort the gradient inside the viewport or cause a color
            // jump when the geometry switches to the final full-screen quad.
            polygon.Clear();
            polygon.Add(positions[i]);
            polygon.Add(positions[i+1]);
            polygon.Add(positions[i+2]);
            Clip(polygon, scratch, 0, 0f, true);
            Clip(scratch, polygon, 0, 1f, false);
            Clip(polygon, scratch, 1, 0f, true);
            Clip(scratch, polygon, 1, 1f, false);
            if (polygon.Count < 3) continue;
            int start = vh.currentVertCount;
            for (int j = 0; j < polygon.Count; j++)
            {
                Vector2 uv = polygon[j];
                UIVertex v = UIVertex.simpleVert;
                v.position = new Vector3(rect.xMin + uv.x * rect.width,
                    rect.yMin + uv.y * rect.height, 0f);
                v.color = showAccent ? PaletteColor(profile,uv,accents[i]) : main;
                vh.AddVert(v);
            }
            for(int j=1;j<polygon.Count-1;j++)vh.AddTriangle(start,start+j,start+j+1);
        }
    }

    private static void Clip(List<Vector2> input,List<Vector2> output,
        int axis,float boundary,bool keepGreater)
    {
        output.Clear();
        if(input.Count==0)return;
        Vector2 previous=input[input.Count-1];
        float pv=axis==0?previous.x:previous.y;
        bool previousInside=keepGreater?pv>=boundary:pv<=boundary;
        foreach(Vector2 point in input)
        {
            float cv=axis==0?point.x:point.y;
            bool inside=keepGreater?cv>=boundary:cv<=boundary;
            if(inside!=previousInside)
            {
                float t=(boundary-pv)/(cv-pv);
                Vector2 hit=Vector2.LerpUnclamped(previous,point,t);
                if(axis==0)hit.x=boundary;else hit.y=boundary;
                output.Add(hit);
            }
            if(inside)output.Add(point);
            previous=point;pv=cv;previousInside=inside;
        }
    }

    private static void Tri(List<Vector2> p, List<int> c, Vector2 a,
        Vector2 b, Vector2 d, int palette)
    {
        p.Add(a); p.Add(b); p.Add(d);
        c.Add(palette); c.Add(palette); c.Add(palette);
    }

    private static void Quad(List<Vector2> p, List<int> c, Vector2 a,
        Vector2 b, Vector2 d, Vector2 e, int palette)
    {
        Tri(p,c,a,b,d,palette); Tri(p,c,a,d,e,palette);
    }

    private static void RectQuad(List<Vector2> p,List<int> c,
        float l,float b,float r,float t,int palette)
    {
        if (r <= l || t <= b) return;
        Quad(p,c,new Vector2(l,b),new Vector2(r,b),
            new Vector2(r,t),new Vector2(l,t),palette);
    }

    private static Vector2 Polar(Vector2 center,float radius,float a,float aspect)
    {
        return center + new Vector2(Mathf.Cos(a)*radius/aspect,Mathf.Sin(a)*radius);
    }

    // A restrained two-plane print palette. The surface is dark enough for
    // the real loading text; the short leading edge carries the brighter hues.
    // Affine vertex shading makes the full-cover endpoint match the moving mesh.
    public static Color32 PaletteColor(int style,Vector2 uv,int plane)
    {
        Color32 low,high,rimLow,rimHigh;
        switch(style)
        {
            case Record:
                low=new Color32(42,31,62,255); high=new Color32(104,69,124,255);
                rimLow=new Color32(249,177,154,255); rimHigh=new Color32(201,172,244,255);
                break;
            case Story:
                low=new Color32(54,33,53,255); high=new Color32(119,68,92,255);
                rimLow=new Color32(246,204,157,255); rimHigh=new Color32(239,145,177,255);
                break;
            case EnterPlay:
                low=new Color32(29,27,48,255); high=new Color32(71,60,115,255);
                rimLow=new Color32(171,183,239,255); rimHigh=new Color32(246,165,181,255);
                break;
            case Retry:
                low=new Color32(34,26,48,255); high=new Color32(95,55,90,255);
                rimLow=new Color32(227,153,182,255); rimHigh=new Color32(249,198,161,255);
                break;
            default:
                low=new Color32(33,34,57,255); high=new Color32(66,85,122,255);
                rimLow=new Color32(195,180,241,255); rimHigh=new Color32(246,208,170,255);
                break;
        }
        float t=Mathf.Clamp01(uv.x)*.35f+Mathf.Clamp01(uv.y)*.65f;
        return plane==0?Color32.Lerp(low,high,t):Color32.Lerp(rimLow,rimHigh,t);
    }

    public static void BuildGeometry(int style,float amount,float aspect,
        int direction,bool opening,bool accent,Vector2 clickOrigin,List<Vector2> p,List<int> c)
    {
        p.Clear(); c.Clear();
        float t = Mathf.Clamp01(amount);
        if (t <= 0f) return;
        // Exact endpoints are independent of aspect ratio and tessellation.
        if (t >= 1f)
        {
            RectQuad(p,c,0f,0f,1f,1f,0);
            return;
        }
        aspect = Mathf.Max(.1f,aspect);
        float emphasis = accent ? Mathf.Sin(t*Mathf.PI) : 0f;
        float band = .038f * emphasis;
        int sign = direction < 0 ? -1 : 1;

        if (style == Record)
        {
            // The confirmed pointer/button location is frozen across both
            // scenes. An expanding solid pulse covers; an expanding aperture
            // reveals. The same physical point is the focus of both.
            Vector2 center = new Vector2(Mathf.Clamp01(clickOrigin.x),
                Mathf.Clamp01(clickOrigin.y));
            float dx = Mathf.Max(center.x,1f-center.x)*aspect;
            float dy = Mathf.Max(center.y,1f-center.y);
            float outer = Mathf.Sqrt(dx*dx+dy*dy)*1.04f;
            float radius = outer*(opening?1f-t:t);
            const int segments = 128;
            for(int i=0;i<segments;i++)
            {
                float a=2f*Mathf.PI*i/segments;
                float b=2f*Mathf.PI*(i+1)/segments;
                Vector2 edgeA=Polar(center,radius,a,aspect);
                Vector2 edgeB=Polar(center,radius,b,aspect);
                if (!opening)
                {
                    float inner=Mathf.Max(0f,radius-band);
                    Vector2 inA=Polar(center,inner,a,aspect);
                    Vector2 inB=Polar(center,inner,b,aspect);
                    if(inner>0f)Tri(p,c,center,inA,inB,0);
                    if(radius>inner)Quad(p,c,inA,edgeA,edgeB,inB,1);
                }
                else
                {
                    float lip=Mathf.Min(outer,radius+band);
                    Vector2 midA=Polar(center,lip,a,aspect);
                    Vector2 midB=Polar(center,lip,b,aspect);
                    Vector2 outA=Polar(center,outer,a,aspect);
                    Vector2 outB=Polar(center,outer,b,aspect);
                    Quad(p,c,midA,outA,outB,midB,0);
                    if(lip>radius)Quad(p,c,edgeA,midA,midB,edgeB,1);
                }
            }
            return;
        }

        if (style == Story)
        {
            // A soft page-shaped sweep: the top and bottom do not arrive
            // together. On reveal it continues off the opposite edge.
            int side=opening?-sign:sign;
            float lower=-.28f+1.28f*t;
            float upper=lower+.28f;
            float lip=band/aspect;
            Vector2 a=new Vector2(-.30f,0),b=new Vector2(lower,0);
            Vector2 d=new Vector2(upper,1),e=new Vector2(-.30f,1);
            Vector2 ba=new Vector2(lower-lip,0),da=new Vector2(upper-lip,1);
            if(side<0)
            {
                a.x=1-a.x;b.x=1-b.x;d.x=1-d.x;e.x=1-e.x;
                ba.x=1-ba.x;da.x=1-da.x;
            }
            Quad(p,c,a,b,d,e,0);
            if(lip>0f)Quad(p,c,ba,b,d,da,1);
            return;
        }

        if (style == ReturnSongs)
        {
            // Side-fold release. The gap remains a single connected opening
            // rather than a large panel sliding over the result.
            float shift=.075f*Mathf.Sin(t*Mathf.PI)*(opening?-sign:sign);
            float left=Mathf.Clamp(t*.5f+shift,0f,t);
            float right=1f-(t-left);
            float lip=band/aspect;
            RectQuad(p,c,0,0,left,1,0);
            RectQuad(p,c,right,0,1,1,0);
            RectQuad(p,c,Mathf.Max(0,left-lip),0,left,1,1);
            RectQuad(p,c,right,0,Mathf.Min(1,right+lip),1,1);
            return;
        }

        // Entering/retrying gameplay closes the old scene in two opposed
        // beats; the destination's own black power-on overlay is unchanged.
        float offset=(style==Retry?.025f:.055f)*Mathf.Sin(t*Mathf.PI);
        float bottom=Mathf.Clamp(t*.5f-offset,0f,t);
        float top=1f-(t-bottom);
        RectQuad(p,c,0,0,1,bottom,0);
        RectQuad(p,c,0,top,1,1,0);
        RectQuad(p,c,0,Mathf.Max(0,bottom-band),1,bottom,1);
        RectQuad(p,c,0,top,1,Mathf.Min(1,top+band),1);
    }
}
