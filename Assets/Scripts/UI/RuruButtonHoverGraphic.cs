using UnityEngine;
using UnityEngine.UI;

// Companion mesh modifier for a single authored graphic.
[DisallowMultipleComponent]
public sealed class RuruButtonHoverGraphic : BaseMeshEffect
{
    internal RuruButtonHoverZoom Owner;
    internal void RefreshGeometry(){if(graphic!=null)graphic.SetVerticesDirty();}
    public override void ModifyMesh(VertexHelper vertices)
    {
        if(!IsActive()||Owner==null||!Owner.isActiveAndEnabled)return;
        var v=new UIVertex();
        for(int i=0;i<vertices.currentVertCount;i++)
        {
            vertices.PopulateUIVertex(ref v,i);
            v.position=Owner.Magnify(graphic.rectTransform,v.position);
            vertices.SetUIVertex(v,i);
        }
    }
}
