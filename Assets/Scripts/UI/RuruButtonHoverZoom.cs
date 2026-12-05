using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Only the rendered vertices are magnified. Layout, hit boxes, input,
// selected colours and existing button-specific animation remain independent.
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class RuruButtonHoverZoom : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler
{
    public const float HoverScale=1.04f;
    public const float TweenSeconds=.19f;
    private Button button;
    private RectTransform root;
    private bool hovered;
    private float amount;
    private readonly List<RuruButtonHoverGraphic> faces=new List<RuruButtonHoverGraphic>();
    private readonly Dictionary<TMP_Text,Action<TMP_TextInfo>> texts=new Dictionary<TMP_Text,Action<TMP_TextInfo>>();

    public static void Attach(Button button)
    {
        if(!Application.isPlaying||button==null)return;
        var zoom=button.GetComponent<RuruButtonHoverZoom>();
        if(zoom==null)zoom=button.gameObject.AddComponent<RuruButtonHoverZoom>();
        zoom.button=button;zoom.root=button.transform as RectTransform;
    }

    private bool HasAuthoredHover()
    {
        // These existing animators already own hover/selection enlargement.
        var legacy=GetComponent<UIHoverScale>();
        var title=GetComponent<TitleButtonAnimation>();
        return (legacy!=null&&legacy.isActiveAndEnabled)||
               (title!=null&&title.isActiveAndEnabled);
    }
    private void BindGraphics()
    {
        if(button==null)return;
        foreach(var graphic in button.GetComponentsInChildren<Graphic>(true))
        {
            // Nested controls have their own hover, never inherit this one.
            if(graphic.GetComponentInParent<Button>(true)!=button)continue;
            if(graphic is TMP_Text text)
            {
                if(texts.ContainsKey(text))continue;
                Action<TMP_TextInfo> handler=info=>ScaleText(text,info);
                texts.Add(text,handler);
                text.OnPreRenderText+=handler;
            }
            else if(graphic is Image||graphic is RawImage)
            {
                var mesh=graphic.GetComponent<RuruButtonHoverGraphic>();
                if(mesh==null)mesh=graphic.gameObject.AddComponent<RuruButtonHoverGraphic>();
                mesh.Owner=this;
                if(!faces.Contains(mesh))faces.Add(mesh);
            }
        }
    }
    public void OnPointerEnter(PointerEventData e)
    {
        if(button==null||HasAuthoredHover())return;
        hovered=true;BindGraphics();
    }
    public void OnPointerExit(PointerEventData e){hovered=false;}
    private void OnApplicationFocus(bool focused){if(!focused)hovered=false;}
    private void LateUpdate()
    {
        if(button==null)return;
        float target=hovered&&button.IsInteractable()&&Application.isFocused&&!HasAuthoredHover()?1f:0f;
        float next=Mathf.MoveTowards(amount,target,Time.unscaledDeltaTime/TweenSeconds);
        if(Mathf.Approximately(amount,next))return;
        amount=next;RefreshGeometry();
    }
    private void RefreshGeometry()
    {
        foreach(var face in faces)if(face!=null)face.RefreshGeometry();
        foreach(var pair in texts)
            if(pair.Key!=null&&pair.Key.isActiveAndEnabled)pair.Key.ForceMeshUpdate();
    }
    public static Vector3 ScaleAround(Vector3 position,Vector3 center,float scale)
        =>center+(position-center)*scale;
    internal Vector3 Magnify(RectTransform graphic,Vector3 position)
    {
        if(root==null||amount<=0f)return position;
        float scale=Mathf.Lerp(1f,HoverScale,RuruMenuFade.Ease(amount));
        // Convert to the button's own coordinate system so the caption,
        // icon and frame grow together even with different anchors/pivots.
        var local=root.InverseTransformPoint(graphic.TransformPoint(position));
        local=ScaleAround(local,root.rect.center,scale);
        return graphic.InverseTransformPoint(root.TransformPoint(local));
    }
    private void ScaleText(TMP_Text text,TMP_TextInfo info)
    {
        if(amount<=0f||text==null||info==null)return;
        for(int i=0;i<info.characterCount;i++)
        {
            var ch=info.characterInfo[i];if(!ch.isVisible)continue;
            var vertices=info.meshInfo[ch.materialReferenceIndex].vertices;
            for(int j=0;j<4;j++)
            {
                int index=ch.vertexIndex+j;
                vertices[index]=Magnify(text.rectTransform,vertices[index]);
            }
        }
    }
    private void OnDisable()
    {
        hovered=false;amount=0;
        RefreshGeometry();
    }
    private void OnDestroy()
    {
        foreach(var pair in texts)if(pair.Key!=null)pair.Key.OnPreRenderText-=pair.Value;
        texts.Clear();
    }
}
