using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>One pooled, raycast-free feedback canvas for ordinary menu/story clicks.
/// Gameplay uses the existing actual-note judgement feedback instead.</summary>
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public sealed class RuruMenuClickFX : MaskableGraphic
{
    private const int Capacity = 6;
    private const float Duration = .24f;
    private struct Pulse { public Vector2 center; public float age; public bool active; }
    private readonly Pulse[] pulses = new Pulse[Capacity];
    private int next;
    private static RuruMenuClickFX instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null) return;
        var host = new GameObject("RuruMenuClickFX_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(host);
        var canvas = host.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 12000;
        var scaler = host.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;
        var child = new GameObject("ClickFeedback", typeof(RectTransform), typeof(CanvasRenderer), typeof(RuruMenuClickFX));
        child.transform.SetParent(host.transform,false);
        var rect = child.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        instance = child.GetComponent<RuruMenuClickFX>();
        instance.raycastTarget = false;
        instance.maskable = false;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SceneManager.activeSceneChanged += SceneChanged;
    }
    protected override void OnDisable()
    {
        SceneManager.activeSceneChanged -= SceneChanged;
        base.OnDisable();
    }
    private void SceneChanged(Scene oldScene, Scene newScene) { Clear(); }
    private void Clear()
    {
        for (int i=0;i<Capacity;i++) pulses[i].active=false;
        SetVerticesDirty();
    }

    public static bool AllowsScene(string scene, bool pausedMenu, bool tutorialDialogue, bool results)
    {
        if (scene == "TitleScene" || scene == "SongSelectScene" || scene == "StoryScene") return true;
        if (scene == "Tutorial") return pausedMenu || tutorialDialogue || results;
        if (scene == "Mouse") return pausedMenu || results;
        return false;
    }
    private static bool CanShow()
    {
        if (!Application.isFocused || SceneLoadingTransition.IsLoading || Cursor.lockState == CursorLockMode.Locked) return false;
        var save=SaveManager.Instance;
        if(save!=null && save.Data!=null && !save.Data.effectDisplay) return false;
        string scene=SceneManager.GetActiveScene().name;
        if(scene!="Mouse" && scene!="Tutorial") return AllowsScene(scene,false,false,false);
        var cursor=FindObjectOfType<PinoMouseCursorUI>();
        bool paused=cursor!=null && cursor.IsPaused && !cursor.IsResumeCountingDown;
        var tutorial=scene=="Tutorial" ? FindObjectOfType<MouseTutorialController>() : null;
        bool dialogue=tutorial!=null && tutorial.IsMenuClickSurface;
        bool results=GameObject.Find("ResultPanel_Runtime")!=null;
        return AllowsScene(scene,paused,dialogue,results);
    }
    private void Update()
    {
        bool click=Input.GetMouseButtonDown(0);
        bool active=false;
        for(int i=0;i<Capacity;i++) if(pulses[i].active){active=true;break;}
        if(!click&&!active)return;
        if(!CanShow()){if(active)Clear();return;}
        if(click)
        {
            Vector2 point;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,Input.mousePosition,null,out point))
            {
                pulses[next]=new Pulse{center=point,age=0f,active=true};
                next=(next+1)%Capacity;
            }
        }
        for(int i=0;i<Capacity;i++)
        {
            if(!pulses[i].active)continue;
            pulses[i].age+=Time.unscaledDeltaTime;
            if(pulses[i].age>=Duration)pulses[i].active=false;
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        for(int i=0;i<Capacity;i++)
        {
            if(!pulses[i].active)continue;
            Pulse p=pulses[i];
            float t=Mathf.Clamp01(p.age/Duration), e=1f-Mathf.Pow(1f-t,3f);
            float fade=1f-Mathf.SmoothStep(0f,1f,t);
            // Short, layered lavender and cream arc segments, with four
            // asymmetric little print-like chips. No glow or screen shake.
            Color lilac=new Color(.76f,.64f,.92f,.88f*fade);
            Color cream=new Color(1f,.95f,.87f,.92f*fade);
            float r=Mathf.Lerp(8f,31f,e);
            for(int arc=0;arc<3;arc++)
            {
                float angle=arc*120f+18f+e*16f;
                Arc(vh,p.center,r,angle,58f,Mathf.Lerp(2.8f,1.1f,t),lilac);
            }
            if(t<.65f)
                Arc(vh,p.center,Mathf.Lerp(4f,17f,e),-45f,270f,1.4f,
                    new Color(1f,.95f,.87f,.7f*(1f-t/.65f)));
            for(int k=0;k<4;k++)
            {
                float angle=(45f+k*90f)*Mathf.Deg2Rad;
                Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 c=p.center+dir*Mathf.Lerp(12f,35f,e);
                Stroke(vh,c,c+dir*Mathf.Lerp(k%2==0?7f:4f,1f,t),Mathf.Lerp(2f,.7f,t),k%2==0?cream:lilac);
            }
        }
    }
    private static void Arc(VertexHelper vh,Vector2 center,float radius,float start,float sweep,float width,Color color)
    {
        const int segments=12;
        for(int i=0;i<segments;i++)
        {
            float a=(start+sweep*i/segments)*Mathf.Deg2Rad,b=(start+sweep*(i+1)/segments)*Mathf.Deg2Rad;
            Stroke(vh,center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,
                center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,width,color);
        }
    }
    private static void Stroke(VertexHelper vh,Vector2 a,Vector2 b,float width,Color color)
    {
        Vector2 d=b-a;
        if(d.sqrMagnitude<.0001f)return;
        Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;
        int k=vh.currentVertCount;
        vh.AddVert(a+n,color,Vector2.zero); vh.AddVert(a-n,color,Vector2.zero);
        vh.AddVert(b-n,color,Vector2.zero); vh.AddVert(b+n,color,Vector2.zero);
        vh.AddTriangle(k,k+1,k+2); vh.AddTriangle(k,k+2,k+3);
    }
}
