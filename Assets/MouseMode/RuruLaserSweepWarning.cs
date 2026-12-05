using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared smooth laser profile, streaming energy surface and warning contours.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruLaserSweepWarning : MaskableGraphic
{
    public const int FlareSegments=12;
    private Rect viewport;
    private Vector2 source, beamEnd;
    private float angleA,angleB,width,progress,phase;
    private int mode;
    private Texture2D energyTexture;
    public override Texture mainTexture
    {
        get { return mode==2&&energyTexture!=null?energyTexture:Texture2D.whiteTexture; }
    }

    public static float MouthHalfWidth(float fullWidth)
    {
        return Mathf.Min(fullWidth*.5f,11f);
    }

    public static float FlareLength(float fullWidth,float length)
    {
        return Mathf.Min(length,Mathf.Clamp(fullWidth*.37f,32f,180f));
    }

    // Rendering and collision share this piecewise-linear sampling of a
    // smooth curve, including the tangent where it joins the straight beam.
    public static float HalfWidthAt(float fullWidth,float length,float distance)
    {
        float flare=FlareLength(fullWidth,length);
        float t=Mathf.Clamp01(distance/Mathf.Max(.001f,flare))*FlareSegments;
        int i=Mathf.Min(FlareSegments-1,Mathf.FloorToInt(t));
        float a=Mathf.Sin(i*Mathf.PI/(2f*FlareSegments));
        float b=Mathf.Sin((i+1)*Mathf.PI/(2f*FlareSegments));
        return Mathf.Lerp(MouthHalfWidth(fullWidth),fullWidth*.5f,Mathf.Lerp(a,b,t-i));
    }

    public void SetEnergyTexture(Texture2D texture)
    {
        if(energyTexture==texture)return;
        energyTexture=texture;
        SetMaterialDirty();
    }

    public void SetGeometry(Rect rect,Vector2 origin,float from,float to,float beamWidth,Color tint)
    {
        if(mode==0&&viewport==rect&&source==origin&&angleA==from&&angleB==to&&width==beamWidth&&color==tint)return;
        bool changed=mode!=0;
        mode=0;viewport=rect;source=origin;angleA=from;angleB=to;width=beamWidth;
        color=tint;
        if(changed)SetMaterialDirty();
        SetVerticesDirty();
    }

    public void SetBeam(Vector2 origin,Vector2 end,float beamWidth,int visualMode,float amount,float streamPhase=0f)
    {
        if(mode==visualMode&&source==origin&&beamEnd==end&&width==beamWidth&&progress==amount&&phase==streamPhase)return;
        bool changed=mode!=visualMode;
        mode=visualMode;source=origin;beamEnd=end;width=beamWidth;progress=amount;phase=streamPhase;
        if(changed)SetMaterialDirty();
        SetVerticesDirty();
    }

    private static float Smooth(float low,float high,float value)
    {
        float t=Mathf.InverseLerp(low,high,value);
        return t*t*(3f-2f*t);
    }

    private static float Bell(float value,float center,float spread)
    {
        float u=(value-center)/spread;
        return Mathf.Exp(-u*u);
    }

    // A tileable energy surface rather than a flat coloured bar. The phase
    // travels along the real beam via UVs using chart time, including pause.
    // U is the transverse profile; V is one full periodic longitudinal tile.
    public static Color EnergySample(float u,float v)
    {
        float z=Mathf.Abs(u);
        float a=v*Mathf.PI*2f;
        // Restrained flat colour bands, not a glossy organic cylinder.
        Color outer=new Color(.66f,.18f,.32f,1f);
        Color body=new Color(.95f,.35f,.46f,1f);
        Color hot=new Color(1f,.94f,.82f,1f);
        Color ink=new Color(.141f,.114f,.204f,1f);
        Color c=Color.Lerp(body,outer,Smooth(.62f,.90f,z));
        // A straight, continuous core keeps the firing direction legible.
        // Moving tapered streaks are parallel to the axis, not wavy veins.
        float core=.22f+.025f*Mathf.Cos(a*3f);
        c=Color.Lerp(c,new Color(1f,.68f,.59f,1f),1f-Smooth(.27f,.40f,z));
        c=Color.Lerp(c,hot,1f-Smooth(core-.025f,core+.025f,z));
        for(int k=0;k<4;k++)
        {
            float lane=(k%2==0?-1f:1f)*(k<2?.48f:.70f);
            float packet=Mathf.Repeat(v*(k<2?2f:3f)+k*.37f,1f);
            float envelope=Smooth(0f,.12f,packet)*(1f-Smooth(.35f,.75f,packet));
            float stripe=(1f-Smooth(.008f,.028f,Mathf.Abs(u-lane)))*envelope;
            c=Color.Lerp(c,hot,stripe*(k<2?.72f:.43f));
        }
        // UV edge strips are mapped to a bounded physical thickness below.
        // No transparent shoulder or dark band swallowing the beam.
        c=Color.Lerp(c,new Color(1f,.64f,.64f,1f),Bell(z,.905f,.009f)*.70f);
        c=Color.Lerp(c,ink,Smooth(.92f,.945f,z));
        c.a=1f;
        return c;
    }

    public static Texture2D BuildEnergyTexture()
    {
        const int w=256,h=512;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,true);
        tex.name="RuruStreamingLaserSurface";
        tex.filterMode=FilterMode.Trilinear;
        tex.wrapModeU=TextureWrapMode.Clamp;
        tex.wrapModeV=TextureWrapMode.Repeat;
        var pixels=new Color32[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            pixels[y*w+x]=EnergySample((x+.5f)/w*2f-1f,(y+.5f)/h);
        tex.SetPixels32(pixels);tex.Apply(true,true);
        return tex;
    }

    private static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb)
    {
        int i=vh.currentVertCount;
        vh.AddVert(a,ca,Vector2.zero);vh.AddVert(b,ca,Vector2.zero);
        vh.AddVert(c,cb,Vector2.zero);vh.AddVert(d,cb,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }

    public static float LiveEdgeWidth(float halfWidth)
    {
        return Mathf.Min(3.0f,Mathf.Max(0f,halfWidth)*.22f);
    }

    private static void TexturedQuad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,
        float va,float vb,Color tint,float ua=0f,float ub=1f)
    {
        int i=vh.currentVertCount;
        vh.AddVert(a,tint,new Vector2(ua,va));vh.AddVert(b,tint,new Vector2(ub,va));
        vh.AddVert(c,tint,new Vector2(ub,vb));vh.AddVert(d,tint,new Vector2(ua,vb));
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
                Vector2 radial=Ray(Mathf.Lerp(angleA,angleB,.75f));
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
        float prevD=0f,prevHalf=MouthHalfWidth(width);
        float tileLength=Mathf.Clamp(width*1.8f,180f,420f);
        float uvShift=Mathf.Repeat(phase*3.1f,1f);
        Color edge=mode==1?new Color(1f,.67f,.72f,.88f+.12f*progress):
            new Color(1f,.78f,.67f,.86f);
        Color wash=new Color(.85f,.30f,.43f,.025f+.045f*progress);
        Color liveTint=new Color(1f,1f,Mathf.Lerp(.94f,1f,progress),1f);
        for(int i=1;i<=FlareSegments+1;i++)
        {
            float dist=i<=FlareSegments?flare*i/FlareSegments:length;
            if(dist-prevD<.001f)continue;
            float half=HalfWidthAt(width,length,dist);
            Vector2 a=source+direction*prevD,b=source+direction*dist;
            Vector2 leftA=a-across*prevHalf,rightA=a+across*prevHalf;
            Vector2 leftB=b-across*half,rightB=b+across*half;
            if(mode==2)
            {
                // Three strips preserve the exact collision contour while
                // preventing the ink edge from thickening on wide lasers.
                float ea=LiveEdgeWidth(prevHalf),eb=LiveEdgeWidth(half);
                Vector2 la=leftA+across*ea,ra=rightA-across*ea;
                Vector2 lb=leftB+across*eb,rb=rightB-across*eb;
                float va=prevD/tileLength-uvShift,vb=dist/tileLength-uvShift;
                TexturedQuad(vh,leftA,la,lb,leftB,va,vb,liveTint,0f,.04f);
                TexturedQuad(vh,la,ra,rb,lb,va,vb,liveTint,.04f,.96f);
                TexturedQuad(vh,ra,rightA,rightB,rb,va,vb,liveTint,.96f,1f);
            }
            else if(mode==1)
            {
                Quad(vh,leftA,rightA,rightB,leftB,wash,wash);
                Stroke(vh,leftA,leftB,2.2f,edge);
                Stroke(vh,rightA,rightB,2.2f,edge);
            }
            else
            {
                // Dashed destination boundaries; the direction arrows
                // explain how the beam travels between them.
                if(i%2!=0||i>FlareSegments)
                {
                    Dashed(vh,leftA,leftB,2.2f,edge);
                    Dashed(vh,rightA,rightB,2.2f,edge);
                }
            }
            prevD=dist;prevHalf=half;
        }
        if(mode==1)Dashed(vh,source,beamEnd,1.6f,new Color(1f,.80f,.76f,.38f+.19f*progress));
    }
}
