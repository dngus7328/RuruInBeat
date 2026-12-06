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
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISubmitHandler
{
    public const float HoverScale=1.04f;
    public const float TweenSeconds=.16f;
    public const float ExitTweenSeconds=.23f;
    public const float TitleHoverScale=1.025f;
    private static RuruButtonHoverZoom pointerOwner;
    private static readonly List<RaycastResult> pointerHits=new List<RaycastResult>();
    private static PointerEventData pointerData;
    private static EventSystem pointerSystem;
    private Button button;
    private RectTransform root;
    private bool hovered,pressed;
    private float amount,pressAmount,pulse;
    private readonly List<RuruButtonHoverGraphic> faces=new List<RuruButtonHoverGraphic>();
    private readonly Dictionary<TMP_Text,Action<TMP_TextInfo>> texts=new Dictionary<TMP_Text,Action<TMP_TextInfo>>();

    public static void Attach(Button button)
    {
        if(!Application.isPlaying||button==null)return;
        var zoom=button.GetComponent<RuruButtonHoverZoom>();
        if(zoom==null)zoom=button.gameObject.AddComponent<RuruButtonHoverZoom>();
        zoom.button=button;zoom.root=button.transform as RectTransform;
        var legacy=button.GetComponent<UIHoverScale>();
        if(legacy!=null&&legacy.enabled)legacy.YieldToMeshFeedback();
    }

    private bool HasAuthoredPress()
    {
        // These existing animators already own hover/selection enlargement.
        var legacy=GetComponent<UIHoverScale>();
        var title=GetComponent<TitleButtonAnimation>();
        return (legacy!=null&&legacy.isActiveAndEnabled)||
               (title!=null&&title.isActiveAndEnabled)||
               (GetComponent<SettingsCategoryButtonAnimation>() is SettingsCategoryButtonAnimation category&&category.isActiveAndEnabled);
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPointerOwner()
    {pointerOwner=null;pointerData=null;pointerSystem=null;pointerHits.Clear();}

    private static void SetPointerOwner(RuruButtonHoverZoom next)
    {
        if(pointerOwner!=next)
        {
            if(pointerOwner!=null)pointerOwner.hovered=pointerOwner.pressed=false;
            pointerOwner=next;
        }
        if(next!=null&&!next.hovered){next.hovered=true;next.BindGraphics();}
    }

    // Recover when a newly created button appears under a stationary cursor.
    // Respect the top actual raycast target (including modal shields).
    public static void SyncPointerHover()
    {
        var system=EventSystem.current;
        if(!Application.isFocused||system==null)
        {SetPointerOwner(null);return;}
        if(pointerSystem!=system||pointerData==null)
        {pointerSystem=system;pointerData=new PointerEventData(system);}
        pointerData.Reset();
        pointerData.position=Input.mousePosition;
        pointerHits.Clear();
        system.RaycastAll(pointerData,pointerHits);
        Button hit=null;
        if(pointerHits.Count>0&&pointerHits[0].gameObject!=null)
            hit=pointerHits[0].gameObject.GetComponentInParent<Button>();
        pointerHits.Clear();
        var next=hit!=null&&hit.IsInteractable()?hit.GetComponent<RuruButtonHoverZoom>():null;
        SetPointerOwner(next!=null&&next.isActiveAndEnabled?next:null);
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
            else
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
        if(button==null||!button.IsInteractable())return;
        SetPointerOwner(this);
    }
    public void OnPointerExit(PointerEventData e){hovered=pressed=false;if(pointerOwner==this)pointerOwner=null;}
    public void OnPointerDown(PointerEventData e)
    {
        if(e.button!=PointerEventData.InputButton.Left||button==null||!button.IsInteractable()||HasAuthoredPress())return;
        BindGraphics();pressed=true;pressAmount=Mathf.Max(pressAmount,.45f);RefreshGeometry();
    }
    public void OnPointerUp(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)pressed=false;}
    public void OnSubmit(BaseEventData e)
    {
        if(button==null||!button.IsInteractable()||HasAuthoredPress())return;
        BindGraphics();pulse=.16f;pressAmount=Mathf.Max(pressAmount,.45f);RefreshGeometry();
    }
    private void OnApplicationFocus(bool focused){if(!focused){hovered=pressed=false;pulse=0f;}}
    private void LateUpdate()
    {
        if(button==null)return;
        bool enabledNow=button.IsInteractable()&&Application.isFocused&&RuruMenuMotion.Effects;
        if(!enabledNow){pressed=false;pulse=0f;}
        if(pressed&&!Input.GetMouseButton(0))pressed=false;
        float dt=Time.unscaledDeltaTime;
        float target=hovered&&enabledNow?1f:0f;
        float next=Mathf.MoveTowards(amount,target,dt/(target>amount?TweenSeconds:ExitTweenSeconds));
        bool down=enabledNow&&!HasAuthoredPress()&&(pressed||pulse>0f);
        float nextPress=Mathf.MoveTowards(pressAmount,down?1f:0f,dt/(down?.075f:.26f));
        pulse=Mathf.Max(0f,pulse-dt);
        if(Mathf.Approximately(amount,next)&&Mathf.Approximately(pressAmount,nextPress))return;
        amount=next;pressAmount=nextPress;RefreshGeometry();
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
        if(root==null||(amount<=0f&&pressAmount<=0f))return position;
        float hoverScale=GetComponent<TitleButtonAnimation>()!=null?TitleHoverScale:HoverScale;
        float scale=Mathf.Lerp(1f,hoverScale,RuruMenuFade.Ease(amount))*(1f-.055f*RuruMenuFade.Ease(pressAmount));
        // Convert to the button's own coordinate system so the caption,
        // icon and frame grow together even with different anchors/pivots.
        var local=root.InverseTransformPoint(graphic.TransformPoint(position));
        local=ScaleAround(local,root.rect.center,scale);
        return graphic.InverseTransformPoint(root.TransformPoint(local));
    }
    private void ScaleText(TMP_Text text,TMP_TextInfo info)
    {
        if((amount<=0f&&pressAmount<=0f)||text==null||info==null)return;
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
        if(pointerOwner==this)pointerOwner=null;
        hovered=pressed=false;amount=pressAmount=pulse=0f;
        RefreshGeometry();
    }
    private void OnDestroy()
    {
        foreach(var pair in texts)if(pair.Key!=null)pair.Key.OnPreRenderText-=pair.Value;
        texts.Clear();
    }
}
