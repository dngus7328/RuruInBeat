using UnityEngine;
using UnityEngine.UI;

// Alter only Image vertices; no RectTransform, raycast or selectable state.
[DisallowMultipleComponent]
public sealed class RuruMenuFaceMotion : BaseMeshEffect
{
    internal RuruMenuMotion Owner;
    internal void SetDirty(){if(graphic!=null)graphic.SetVerticesDirty();}
    public override void ModifyMesh(VertexHelper vertices)
    {
        if(!IsActive()||Owner==null||!Owner.isActiveAndEnabled)return;
        var scale=Owner.FaceScale;
        float light=Owner.FaceBrightness;
        Vector2 center=graphic.rectTransform.rect.center;
        UIVertex vertex=new UIVertex();
        for(int i=0;i<vertices.currentVertCount;i++)
        {
            vertices.PopulateUIVertex(ref vertex,i);
            Vector3 p=vertex.position;
            p.x=center.x+(p.x-center.x)*scale.x;
            p.y=center.y+(p.y-center.y)*scale.y;
            vertex.position=p;
            Color32 c=vertex.color;
            c.r=(byte)Mathf.Clamp(Mathf.RoundToInt(c.r*light),0,255);
            c.g=(byte)Mathf.Clamp(Mathf.RoundToInt(c.g*light),0,255);
            c.b=(byte)Mathf.Clamp(Mathf.RoundToInt(c.b*light),0,255);
            vertex.color=c;
            vertices.SetUIVertex(vertex,i);
        }
    }
}
