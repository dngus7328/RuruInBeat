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
        Color shell=new Color(.86f,.23f,.40f,1f);
        Color inner=new Color(1f,.54f,.56f,1f);
        Color hot=new Color(1f,.96f,.83f,1f);
        Color ink=new Color(.141f,.114f,.204f,1f);
        Color c=Color.Lerp(shell,inner,1f-Smooth(.30f,.93f,z));
        float center=.025f*Mathf.Sin(a*2f)+.013f*Mathf.Sin(a*5f);
        float coreWidth=.18f+.025f*Mathf.Sin(a*3f+.8f);
        c=Color.Lerp(c,hot,Bell(u,center,coreWidth)*.92f);

        // Stretched, interwoven streams. Their brightness envelopes vary
        // along the beam; no oversized decorative drops or solid stripes.
        float streams=0f;
        for(int k=0;k<6;k++)
        {
            float sign=k%2==0?-1f:1f;
            int band=k/2;
            float lane=sign*(.27f+.23f*band)+
                .065f*Mathf.Sin(a*(1f+band)+k*1.73f)+.022f*Mathf.Sin(a*5f+k);
            float envelope=.5f+.5f*Mathf.Sin(a*(2f+band)+k*2.1f);
            streams+=Bell(u,lane,.026f+.008f*band)*(.18f+.82f*envelope*envelope);
        }
        float ripple=.5f+.5f*Mathf.Sin(a*4f+u*8f+Mathf.Sin(a*2f)*1.4f);
        c=Color.Lerp(c,hot,Mathf.Clamp01(streams*.34f+.055f*ripple*(1f-z)));
        // A thin coral inner keyline followed by a solid ink boundary.
        // Keep the boundary INSIDE the collision profile; no invisible
        // dangerous margin or extra visible hit width.
        c=Color.Lerp(c,new Color(1f,.68f,.68f,1f),Bell(z,.85f,.018f)*.72f);
        c=Color.Lerp(c,ink,Smooth(.865f,.90f,z));
        c.a=Mathf.Lerp(.94f,1f,Smooth(.78f,.90f,z))*(1f-Smooth(.993f,1.008f,z));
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

    private static void TexturedQuad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,
        float va,float vb,Color tint)
    {
        int i=vh.currentVertCount;
        vh.AddVert(a,tint,new Vector2(0f,va));vh.AddVert(b,tint,new Vector2(1f,va));
        vh.AddVert(c,tint,new Vector2(1f,vb));vh.AddVert(d,tint,new Vector2(0f,vb));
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
        Color edge=mode==1?new Color(1f,.61f,.68f,.76f+.20f*progress):
            new Color(1f,.76f,.52f,.72f);
        Color wash=new Color(.85f,.30f,.43f,.018f+.035f*progress);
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
                TexturedQuad(vh,leftA,rightA,rightB,leftB,
                    prevD/tileLength-uvShift,dist/tileLength-uvShift,liveTint);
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
