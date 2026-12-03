using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the original sprite and UVs. Only the departure uses a subdivided
/// alpha mesh so the lower part dissolves before the upper part.
/// </summary>
[AddComponentMenu("")]
public sealed class MouseEnemyDepartureImage : Image
{
    private float departure;
    private const int Rows = 24;

    public void SetDeparture(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Abs(departure-value)<.00001f) return;
        departure=value;
        SetVerticesDirty();
    }

    public static float DepartureAlpha(float y,float progress)
    {
        float edge=Mathf.Lerp(-.20f,1.20f,Mathf.Clamp01(progress));
        return Mathf.SmoothStep(0f,1f,Mathf.Clamp01((y-edge)/.20f+.5f));
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        base.OnPopulateMesh(vh);
        if(departure<=0f || vh.currentVertCount!=4) return;
        // Image.Type.Simple generates a quad; its UVs already address the
        // active frame within the sheet and include preserveAspect/padding.
        UIVertex bl=default,tl=default,tr=default,br=default;
        vh.PopulateUIVertex(ref bl,0);
        vh.PopulateUIVertex(ref tl,1);
        vh.PopulateUIVertex(ref tr,2);
        vh.PopulateUIVertex(ref br,3);
        vh.Clear();
        for(int row=0;row<=Rows;row++)
        {
            float y=row/(float)Rows;
            float opacity=DepartureAlpha(y,departure);
            vh.AddVert(Interpolate(bl,tl,y,opacity));
            vh.AddVert(Interpolate(br,tr,y,opacity));
            if(row==0) continue;
            int a=(row-1)*2,b=row*2;
            vh.AddTriangle(a,b,b+1);
            vh.AddTriangle(b+1,a+1,a);
        }
    }

    private static UIVertex Interpolate(UIVertex a,UIVertex b,float y,float opacity)
    {
        UIVertex v=a;
        v.position=Vector3.Lerp(a.position,b.position,y);
        v.uv0=Vector4.Lerp(a.uv0,b.uv0,y);
        Color32 c=Color32.Lerp(a.color,b.color,y);
        c.a=(byte)Mathf.RoundToInt(c.a*opacity);
        v.color=c;
        return v;
    }
}
