using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Native Unity stencil writer for separate lower color faces.
// Coordinates are in score-local space, converted to the mask rect origin.
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
[DisallowMultipleComponent]
public sealed class RuruPerfectScoreMintMask : MaskableGraphic
{
    private readonly List<Vector4> strips=new List<Vector4>();
    private Vector2 origin;

    public void SetStrips(IEnumerable<Vector4> values,Vector2 localOrigin)
    {
        strips.Clear();strips.AddRange(values);
        origin=localOrigin;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        foreach(var strip in strips)
        {
            int i=vh.currentVertCount;
            float x0=strip.x-origin.x,x1=strip.y-origin.x;
            float y0=strip.z-origin.y,y1=strip.w-origin.y;
            if(x1<=x0)continue;
            vh.AddVert(new Vector3(x0,0f,0f),color,Vector2.zero);
            vh.AddVert(new Vector3(x0,y0,0f),color,Vector2.zero);
            vh.AddVert(new Vector3(x1,y1,0f),color,Vector2.zero);
            vh.AddVert(new Vector3(x1,0f,0f),color,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2);
            vh.AddTriangle(i,i+2,i+3);
        }
    }
}
