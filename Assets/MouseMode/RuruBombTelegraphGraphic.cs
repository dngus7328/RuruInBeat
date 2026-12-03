using UnityEngine;
using UnityEngine.UI;

/// <summary>Visual-only bomb countdown and short motion accents.
/// The released pellets remain the authoritative hazards.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruBombTelegraphGraphic : MaskableGraphic
{
    public const float FlashSeconds=.28f;
    private Vector2 target,position,direction;
    private float size,progress,travel,armed,elapsed;
    private bool firing,optionalMotion;

    public static float FlightProgress(float prep,float travelFraction)
    {
        return Mathf.Clamp01(prep/Mathf.Clamp(travelFraction,.20f,.78f));
    }

    public static float ArmedProgress(float prep,float travelFraction)
    {
        return Mathf.InverseLerp(Mathf.Clamp(travelFraction,.20f,.78f),1f,prep);
    }

    public static float BombSize(float pelletSize)
    {
        return Mathf.Clamp(pelletSize*2.65f,74f,104f);
    }

    public void SetPreview(Vector2 origin,Vector2 goal,Vector2 current,float diameter,
        float prep,float flight,float charge,bool effects)
    {
        firing=false;target=goal;position=current;direction=(goal-origin).normalized;
        size=diameter;progress=Mathf.Clamp01(prep);travel=flight;armed=charge;optionalMotion=effects;
        SetVerticesDirty();
    }

    public void SetExplosion(Vector2 goal,float diameter,float seconds,bool effects)
    {
        firing=true;target=goal;size=diameter;elapsed=Mathf.Max(0f,seconds);optionalMotion=effects;
        SetVerticesDirty();
    }

    private static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb)
    {
        int i=vh.currentVertCount;
        vh.AddVert(a,ca,Vector2.zero);vh.AddVert(b,ca,Vector2.zero);
        vh.AddVert(c,cb,Vector2.zero);vh.AddVert(d,cb,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }

    private static Vector2 Radial(float degrees)
    {
        float a=degrees*Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a),Mathf.Sin(a));
    }

    private static void Arc(VertexHelper vh,Vector2 center,float radius,float thickness,
        float start,float end,Color tint)
    {
        if(end<=start)return;
        int steps=Mathf.Max(1,Mathf.CeilToInt((end-start)/6f));
        float inner=Mathf.Max(0f,radius-thickness*.5f),outer=radius+thickness*.5f;
        for(int i=0;i<steps;i++)
        {
            Vector2 a=Radial(Mathf.Lerp(start,end,i/(float)steps));
            Vector2 b=Radial(Mathf.Lerp(start,end,(i+1)/(float)steps));
            Quad(vh,center+a*inner,center+a*outer,center+b*outer,center+b*inner,tint,tint);
        }
    }

    private static void Disc(VertexHelper vh,Vector2 center,float radius,Color middle,Color edge)
    {
        const int steps=32;
        for(int i=0;i<steps;i++)
        {
            Vector2 a=center+Radial(360f*i/steps)*radius,b=center+Radial(360f*(i+1)/steps)*radius;
            int index=vh.currentVertCount;
            vh.AddVert(center,middle,Vector2.zero);vh.AddVert(a,edge,Vector2.zero);vh.AddVert(b,edge,Vector2.zero);
            vh.AddTriangle(index,index+1,index+2);
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(size<1f)return;
        Color amber=new Color(1f,.78f,.43f,.88f);
        Color coral=new Color(1f,.42f,.47f,.98f);
        if(firing)
        {
            float t=Mathf.Clamp01(elapsed/FlashSeconds);
            if(t>=1f)return;
            float fade=1f-t;
            float impact=1f-Mathf.Clamp01(elapsed/.09f);
            if(impact>0f)
            {
                Disc(vh,target,size*(.38f+.24f*t),
                    new Color(1f,.92f,.73f,impact*.90f),new Color(1f,.44f,.37f,0f));
            }
            // Two fast expanding, broken wavefronts. Neither is a collider.
            if(optionalMotion)
            {
                float r=size*(.39f+1.00f*Mathf.Sqrt(t));
                for(int i=0;i<8;i++)
                {
                    float a=i*45f+8f;
                    Arc(vh,target,r,Mathf.Lerp(6f,1.6f,t),a,a+24f,
                        new Color(1f,.63f,.43f,fade*.78f));
                }
                float s=Mathf.Clamp01((t-.12f)/.88f);
                if(t>.12f)
                    Arc(vh,target,size*(.35f+.85f*s),2f,0f,360f,
                        new Color(1f,.79f,.62f,(1f-s)*.48f));
            }
            return;
        }
        // A compact segmented fuse at the destination. The remaining
        // segments disappear one by one; not a circular damage footprint.
        float radius=size*.62f;
        float remaining=(1f-progress)*8f;
        Color active=Color.Lerp(amber,coral,Mathf.Max(armed,progress*.5f));
        for(int i=0;i<8;i++)
        {
            float start=90f-i*45f-34f;
            Arc(vh,target,radius,2.2f,start,start+33f,new Color(.55f,.34f,.42f,.45f));
            float fraction=Mathf.Clamp01(remaining-i);
            if(fraction>0f)
                Arc(vh,target,radius,4.4f,start+33f*(1f-fraction),start+33f,active);
        }
        // Four inward-facing corner marks, no crosshair through the center.
        for(int i=0;i<4;i++)
        {
            float a=45f+i*90f;
            Arc(vh,target,radius+7f,2f,a-7f,a+7f,active);
        }
        // Short detached energy traces immediately behind the moving bomb.
        // Their total length is capped at one body, never tethered to Enemy01.
        if(optionalMotion&&travel>0.02f&&travel<.985f&&direction.sqrMagnitude>.5f)
        {
            Vector2 across=new Vector2(-direction.y,direction.x);
            float fade=Mathf.Min(1f,travel*9f)*Mathf.Min(1f,(1f-travel)*12f);
            for(int i=0;i<3;i++)
            {
                float offset=size*(.50f+i*.19f);
                Vector2 c=position-direction*offset+across*(i==1?size*.10f:0f);
                float len=size*(.17f-i*.03f),wide=size*(.047f-i*.009f);
                Color tip=new Color(1f,.77f,.43f,fade*(.62f-i*.15f));
                Color tail=new Color(1f,.49f,.38f,0f);
                Quad(vh,c-direction*len-across*wide,c-direction*len+across*wide,
                    c+direction*len+across*wide*.4f,c+direction*len-across*wide*.4f,tail,tip);
            }
        }
    }

    // A small stylized energy bomb, not a rescaled shrapnel/coin sprite.
    // Flat shaded shell, integrated fuse, and contrasting energy chamber.
    private static float Box(float x,float y,float cx,float cy,float hx,float hy)
    {
        float dx=Mathf.Abs(x-cx)-hx,dy=Mathf.Abs(y-cy)-hy;
        return Mathf.Sqrt(Mathf.Max(dx,0f)*Mathf.Max(dx,0f)+Mathf.Max(dy,0f)*Mathf.Max(dy,0f))+
            Mathf.Min(Mathf.Max(dx,dy),0f);
    }

    private static float Circle(float x,float y,float cx,float cy,float r)
    {
        return Mathf.Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy))-r;
    }

    public static Color BombSample(float x,float y)
    {
        Color ink=new Color(.23f,.14f,.27f,1f);
        Color shell=new Color(.88f,.38f,.32f,1f);
        Color light=new Color(1f,.71f,.40f,1f);
        Color dark=new Color(.43f,.23f,.34f,1f);
        Color gold=new Color(1f,.88f,.59f,1f);
        float body=Circle(x,y,0f,-.09f,.69f);
        float cap=Box(x,y,0f,.63f,.23f,.19f);
        float lug=Mathf.Min(Box(x,y,-.68f,-.08f,.12f,.19f),Box(x,y,.68f,-.08f,.12f,.19f));
        float fuse=Box(x,y,0f,.85f,.105f,.10f);
        float shape=Mathf.Min(Mathf.Min(body,cap),Mathf.Min(lug,fuse));
        float aa=Mathf.Clamp01(.5f-shape*128f);
        if(aa<=0f)return Color.clear;
        Color c=ink;
        if(body<-.075f)
        {
            c=y>.05f?light:shell;
            if(y<-.47f)c=dark;
            float ring=Circle(x,y,0f,-.09f,.46f);
            if(ring<0f)c=ink;
            if(ring<-.07f)c=dark;
            float diamond=Mathf.Abs(x)*.95f+Mathf.Abs(y+.09f);
            if(diamond<.34f)c=light;
            if(diamond<.21f)c=gold;
            // Short diagonal shell seams and a small upper highlight.
            if(Mathf.Abs(Mathf.Abs(x)-(.51f-.12f*y))<.025f&&y>-.41f&&y<.27f)c=ink;
            if(y>.35f&&y<.40f&&x<-.13f&&x>-.40f)c=gold;
        }
        if(cap<-.035f&&y>.49f)c=y>.68f?light:dark;
        if(lug<-.03f&&Mathf.Abs(x)>.60f)c=dark;
        if(fuse<-.02f&&y>.78f)c=gold;
        c.a=aa;return c;
    }

    public static Texture2D BuildBombTexture()
    {
        const int size=256;
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,true);
        tex.name="RuruEnergyBomb";
        tex.filterMode=FilterMode.Trilinear;tex.wrapMode=TextureWrapMode.Clamp;
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            pixels[y*size+x]=BombSample((x+.5f)/size*2f-1f,(y+.5f)/size*2f-1f);
        tex.SetPixels32(pixels);tex.Apply(true,true);
        return tex;
    }
}
