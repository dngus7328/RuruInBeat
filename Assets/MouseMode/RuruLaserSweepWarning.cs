using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared tapered laser geometry, warning boundaries and direction cues.
/// Only the director owns collision; this graphic never receives input.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruLaserSweepWarning : MaskableGraphic
{
    private Rect viewport;
    private Vector2 source, beamEnd;
    private float angleA,angleB,width,progress;
    private int mode; // 0 directional arc, 1 warning, 2 live beam, 3 end outline

    public static float MouthHalfWidth(float fullWidth)
    {
        return Mathf.Min(fullWidth*.5f,11f);
    }

    public static float FlareLength(float fullWidth,float length)
    {
        return Mathf.Min(length,Mathf.Max(40f,fullWidth*.62f));
    }

    public static float HalfWidthAt(float fullWidth,float length,float distance)
    {
        float flare=FlareLength(fullWidth,length);
        return Mathf.Lerp(MouthHalfWidth(fullWidth),fullWidth*.5f,
            Mathf.Clamp01(distance/Mathf.Max(.001f,flare)));
    }

    public void SetGeometry(Rect rect,Vector2 origin,float from,float to,float beamWidth,Color tint)
    {
        if(mode==0&&viewport==rect&&source==origin&&angleA==from&&angleB==to&&width==beamWidth&&color==tint)return;
        mode=0;viewport=rect;source=origin;angleA=from;angleB=to;width=beamWidth;
        color=tint;SetVerticesDirty();
    }

    public void SetBeam(Vector2 origin,Vector2 end,float beamWidth,int visualMode,float amount)
    {
        if(mode==visualMode&&source==origin&&beamEnd==end&&width==beamWidth&&progress==amount)return;
        mode=visualMode;source=origin;beamEnd=end;width=beamWidth;progress=amount;
        SetVerticesDirty();
    }

    private static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb)
    {
        int i=vh.currentVertCount;
        vh.AddVert(a,ca,Vector2.zero);vh.AddVert(b,ca,Vector2.zero);
        vh.AddVert(c,cb,Vector2.zero);vh.AddVert(d,cb,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }

    private static void Stroke(VertexHelper vh,Vector2 a,Vector2 b,float thickness,Color tint)
    {
        Vector2 v=b-a;
        if(v.sqrMagnitude<.0001f)return;
        Vector2 n=new Vector2(-v.y,v.x).normalized*thickness*.5f;
        Quad(vh,a-n,a+n,b+n,b-n,tint,tint);
    }

    private static void Dashed(VertexHelper vh,Vector2 a,Vector2 b,float thickness,Color tint)
    {
        float length=Vector2.Distance(a,b);
        if(length<.001f)return;
        Vector2 dir=(b-a)/length;
        for(float d=0f;d<length;d+=32f)
            Stroke(vh,a+dir*d,a+dir*Mathf.Min(d+18f,length),thickness,tint);
    }

    private static Vector2 Ray(float angle)
    {
        float a=angle*Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(a),-Mathf.Cos(a));
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(mode==0)
        {
            // No filled sector: small arrows show direction, while the
            // first/last beam contours separately mark the swept limits.
            float delta=angleB-angleA;
            int samples=Mathf.Max(2,Mathf.CeilToInt(Mathf.Abs(delta)/4f)+1);
            for(int ring=0;ring<2;ring++)
            {
                float radius=ring==0?112f:218f;
                Vector2 previous=source+Ray(angleA)*radius;
                for(int i=1;i<samples;i++)
                {
                    float a=Mathf.Lerp(angleA,angleB,i/(float)(samples-1));
                    Vector2 current=source+Ray(a)*radius;
                    if(i%3!=0)Stroke(vh,previous,current,2.5f,color);
                    previous=current;
                }
                float arrowAngle=Mathf.Lerp(angleA,angleB,.75f);
                Vector2 radial=Ray(arrowAngle);
                Vector2 tip=source+radial*radius;
                Vector2 tangent=new Vector2(-radial.y,radial.x)*Mathf.Sign(delta);
                Stroke(vh,tip,tip-tangent*14f+radial*7f,2.8f,color);
                Stroke(vh,tip,tip-tangent*14f-radial*7f,2.8f,color);
            }
            return;
        }
        float length=Vector2.Distance(source,beamEnd);
        if(length<.001f)return;
        Vector2 direction=(beamEnd-source)/length;
        Vector2 across=new Vector2(-direction.y,direction.x);
        float flare=FlareLength(width,length);
        Vector2 mid=source+direction*flare;
        float h0=MouthHalfWidth(width),h1=width*.5f;
        if(mode==1||mode==3)
        {
            // Very faint current path only; future end is dashed and unfilled.
            Color edge=mode==1?new Color(1f,.55f,.64f,.72f+.24f*progress):
                new Color(1f,.72f,.43f,.68f);
            if(mode==1)
            {
                Color wash=new Color(.85f,.30f,.43f,.025f+.045f*progress);
                Quad(vh,source-across*h0,source+across*h0,mid+across*h1,mid-across*h1,wash,wash);
                Quad(vh,mid-across*h1,mid+across*h1,beamEnd+across*h1,beamEnd-across*h1,wash,wash);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector2 a=source+across*h0*sign,b=mid+across*h1*sign,c=beamEnd+across*h1*sign;
                if(mode==1){Stroke(vh,a,b,2.5f,edge);Stroke(vh,b,c,2.5f,edge);}
                else {Dashed(vh,a,b,2.5f,edge);Dashed(vh,b,c,2.5f,edge);}
            }
            if(mode==1)Dashed(vh,source,beamEnd,2f,new Color(1f,.80f,.76f,.40f+.25f*progress));
            return;
        }
        // Matte, readable hazard silhouette with layered flat colour. The
        // entire collision shape remains visible; no saturated bloom wash.
        Color outline=new Color(.29f,.075f,.19f,.98f);
        Color shell=new Color(.93f,.31f,.44f,.94f);
        Color inside=new Color(1f,.58f,.57f,.88f);
        Color core=new Color(1f,.91f,.77f,.97f);
        Color[] bands={outline,shell,inside,core,inside,shell,outline};
        float[] edges={-1f,-.94f,-.78f,-.20f,.20f,.78f,.94f,1f};
        for(int i=0;i<bands.Length;i++)
        {
            Color tint=bands[i];
            if(i!=0&&i!=6)tint=Color.Lerp(tint,new Color(1f,.95f,.84f,tint.a),progress*.16f);
            float lo=edges[i],hi=edges[i+1];
            Quad(vh,source+across*h0*lo,source+across*h0*hi,mid+across*h1*hi,mid+across*h1*lo,tint,tint);
            Quad(vh,mid+across*h1*lo,mid+across*h1*hi,beamEnd+across*h1*hi,beamEnd+across*h1*lo,tint,tint);
        }
    }
}
