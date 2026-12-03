using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Opaque, resolution-independent transition matte. Two colors at
/// most. Geometry is also exposed to EditMode tests, so coverage tests use
/// the exact triangles drawn by the runtime Graphic.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruTransitionMatte : MaskableGraphic
{
    public const int Record = 0, EnterPlay = 1, Retry = 2, Story = 3, ReturnSongs = 4;
    private readonly List<Vector2> positions = new List<Vector2>(1600);
    private readonly List<int> accents = new List<int>(1600);
    private float coverage;
    private int profile, direction = 1;
    private bool revealing, showAccent;
    private Color32 secondary;

    public void SetState(int style, float amount, int travelDirection,
        bool opening, bool accent, Color32 accentColor)
    {
        profile = style;
        coverage = Mathf.Clamp01(amount);
        direction = travelDirection < 0 ? -1 : 1;
        revealing = opening;
        showAccent = accent;
        secondary = accentColor;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        if (rect.width <= 0f || rect.height <= 0f) return;
        BuildGeometry(profile, coverage, rect.width / rect.height,
            direction, revealing, showAccent, positions, accents);
        Color32 main = color;
        for (int i = 0; i < positions.Count; i += 3)
        {
            int start = vh.currentVertCount;
            for (int j = 0; j < 3; j++)
            {
                Vector2 uv = positions[i+j];
                UIVertex v = UIVertex.simpleVert;
                v.position = new Vector3(rect.xMin + uv.x * rect.width,
                    rect.yMin + uv.y * rect.height, 0f);
                v.color = accents[i+j] == 0 ? main : secondary;
                vh.AddVert(v);
            }
            vh.AddTriangle(start, start+1, start+2);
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

    public static void BuildGeometry(int style,float amount,float aspect,
        int direction,bool opening,bool accent,List<Vector2> p,List<int> c)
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
        float band = .013f * emphasis;
        int sign = direction < 0 ? -1 : 1;

        if (style == Record)
        {
            // The circle is circular in pixels, not stretched with the canvas.
            // Close on the outgoing selection focus and open on the new one.
            float cx = sign > 0 ? (opening ? .5f : .69f) :
                (opening ? .69f : .5f);
            Vector2 center = new Vector2(cx,.5f);
            float dx = Mathf.Max(cx,1f-cx)*aspect;
            float outer = Mathf.Sqrt(dx*dx+.25f)*1.02f;
            float radius = outer*(1f-t);
            float lip = Mathf.Min(outer,radius+band);
            const int segments = 96;
            for(int i=0;i<segments;i++)
            {
                float a=2f*Mathf.PI*i/segments;
                float b=2f*Mathf.PI*(i+1)/segments;
                Vector2 inA=Polar(center,radius,a,aspect),inB=Polar(center,radius,b,aspect);
                Vector2 midA=Polar(center,lip,a,aspect),midB=Polar(center,lip,b,aspect);
                Vector2 outA=Polar(center,outer,a,aspect),outB=Polar(center,outer,b,aspect);
                Quad(p,c,midA,midB,outB,outA,0);
                if (lip>radius) Quad(p,c,inA,inB,midB,midA,1);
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
