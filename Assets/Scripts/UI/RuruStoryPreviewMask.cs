using UnityEngine;
using UnityEngine.UI;

// Stencil geometry registered to the original 1063x448 L09_PreviewFrame.
// Coordinates are in source pixels measured from the top-left. The contour
// sits inside the frame's antialiased stroke, not on the rectangular cutout.
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RuruStoryPreviewMask : MaskableGraphic
{
    public const float ReferenceWidth=1063f, ReferenceHeight=448f;
    private static readonly Vector2[] outline=
    {
        new Vector2(15.5f,5.5f),
        new Vector2(1047.5f,5.5f),
        new Vector2(1057.5f,15.5f),
        new Vector2(1057.5f,432f),
        new Vector2(1047.5f,442f),
        new Vector2(15.5f,442f),
        new Vector2(5.5f,432f),
        new Vector2(5.5f,15.5f)
    };

    public static Vector2[] GetReferenceOutline() => (Vector2[])outline.Clone();

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r=rectTransform.rect;
        for(int i=0;i<outline.Length;i++)
        {
            Vector2 p=outline[i];
            var v=UIVertex.simpleVert;
            v.color=color;
            v.position=new Vector3(r.xMin+p.x/ReferenceWidth*r.width,
                r.yMax-p.y/ReferenceHeight*r.height,0f);
            mesh.AddVert(v);
        }
        for(int i=1;i<outline.Length-1;i++)mesh.AddTriangle(0,i,i+1);
    }
}
