using UnityEngine;
using UnityEngine.UI;

/// <summary>Non-damaging preview of a swept beam; collision is in the director.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruLaserSweepWarning : MaskableGraphic
{
    private Rect viewport;
    private Vector2 source;
    private float angleA,angleB,width;
    public void SetGeometry(Rect rect,Vector2 origin,float from,float to,float beamWidth,Color tint)
    {
        if(viewport==rect&&source==origin&&angleA==from&&angleB==to&&width==beamWidth&&color==tint)return;
        viewport=rect;source=origin;angleA=from;angleB=to;width=beamWidth;
        color=tint;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int samples=Mathf.Max(2,Mathf.CeilToInt(Mathf.Abs(angleB-angleA)/2f)+1);
        for(int i=0;i<samples;i++)
        {
            float radians=Mathf.Lerp(angleA,angleB,i/(float)(samples-1))*Mathf.Deg2Rad;
            Vector2 direction=new Vector2(Mathf.Sin(radians),-Mathf.Cos(radians));
            Vector2 end=MouseModeBulletDirector.ProjectileRayExit(viewport,source,direction);
            Vector2 across=new Vector2(-direction.y,direction.x)*width*.5f;
            // The preview includes beam width at both angular boundaries.
            // A strip along each ray joins to its neighbor without layering.
            Vector2 near=source+across*(i==0?-1f:i==samples-1?1f:0f)*Mathf.Sign(angleB-angleA);
            Vector2 far=end+across*(i==0?-1f:i==samples-1?1f:0f)*Mathf.Sign(angleB-angleA);
            int idx=vh.currentVertCount;
            vh.AddVert(near,color,Vector2.zero);
            vh.AddVert(far,color,Vector2.zero);
            if(i>0)
            {
                vh.AddTriangle(idx-2,idx-1,idx);
                vh.AddTriangle(idx,idx-1,idx+1);
            }
        }
    }
}
