using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Pooled uGUI click feedback for non-playing screens.</summary>
[DefaultExecutionOrder(-8000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas),typeof(CanvasScaler))]
public sealed class RuruMenuClickFX : MonoBehaviour
{
    private const int Capacity=8;
    private const float Duration=.32f;
    private sealed class Pulse
    {
        public RectTransform root;
        public Image dark,ring,core,arcA,arcB;
        public Image[] chips;
        public float age;
        public bool full;
    }
    private readonly Pulse[] pulses=new Pulse[Capacity];
    private int next;
    private RectTransform canvasRect;
    private Sprite ringSprite,arcSprite,chipSprite;
    private static RuruMenuClickFX instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic(){instance=null;}

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InstallBeforeScene(){Install();}

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if(instance!=null)return;
        var host=new GameObject("RuruMenuClickFX_Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        DontDestroyOnLoad(host);
        var canvas=host.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=29990; // Beneath loading cover, above scene UI.
        var scaler=host.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight=.5f;
        instance=host.AddComponent<RuruMenuClickFX>();
    }
    private void Awake()
    {
        // Build the persistent pool on first use as well as at startup.
        // During scene activation or editor teardown, a child or an entire
        // slot may no longer exist even though its managed Pulse still does.
        EnsureResources();
        for(int i=0;i<Capacity;i++)EnsurePulse(i);
    }

    private bool EnsureResources()
    {
        if(canvasRect==null)canvasRect=GetComponent<RectTransform>();
        if(canvasRect==null)return false;
        if(ringSprite==null||ringSprite.texture==null)
            ringSprite=MakeSprite("MenuClickRing",false,false);
        if(arcSprite==null||arcSprite.texture==null)
            arcSprite=MakeSprite("MenuClickArc",true,false);
        if(chipSprite==null||chipSprite.texture==null)
            chipSprite=MakeSprite("MenuClickChip",false,true);
        return true;
    }

    private bool IsUsable(Pulse p)
    {
        if(p==null||p.root==null||p.root.parent!=canvasRect||
            p.dark==null||p.ring==null||p.core==null||p.arcA==null||p.arcB==null||
            p.chips==null||p.chips.Length!=4)return false;
        if(p.dark.sprite!=ringSprite||p.ring.sprite!=ringSprite||
            p.core.sprite!=chipSprite||p.arcA.sprite!=arcSprite||p.arcB.sprite!=arcSprite)return false;
        for(int k=0;k<p.chips.Length;k++)
            if(p.chips[k]==null||p.chips[k].sprite!=chipSprite)return false;
        return true;
    }

    private Pulse EnsurePulse(int index)
    {
        if(!EnsureResources())return null;
        var old=pulses[index];
        if(IsUsable(old))return old;
        if(old!=null&&old.root!=null)
        {
            old.root.gameObject.SetActive(false);
            DestroyOwned(old.root.gameObject);
        }
        pulses[index]=null;
        var obj=new GameObject("ClickPulse_"+index,typeof(RectTransform));
        obj.SetActive(false);
        var root=obj.GetComponent<RectTransform>();
        root.SetParent(canvasRect,false);
        root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
        root.sizeDelta=Vector2.one;
        var p=new Pulse{root=root,dark=Part(root,"Contrast",ringSprite),ring=Part(root,"Ring",ringSprite),
            core=Part(root,"Core",chipSprite),arcA=Part(root,"ArcA",arcSprite),arcB=Part(root,"ArcB",arcSprite),chips=new Image[4]};
        for(int k=0;k<4;k++)p.chips[k]=Part(root,"Chip_"+k,chipSprite);
        pulses[index]=p;
        return p;
    }

    private static void DestroyOwned(Object value)
    {
        if(value==null)return;
        if(Application.isPlaying)Destroy(value);
        else DestroyImmediate(value);
    }
    private static Image Part(Transform parent,string name,Sprite sprite)
    {
        var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
        var rt=obj.GetComponent<RectTransform>();
        rt.SetParent(parent,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.sizeDelta=Vector2.one;
        var img=obj.GetComponent<Image>();
        img.sprite=sprite;
        img.raycastTarget=false;
        img.maskable=false;
        return img;
    }
    private static Sprite MakeSprite(string name,bool arc,bool chip)
    {
        const int size=128;
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
        tex.name=name;tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float dx=x+.5f-size*.5f,dy=y+.5f-size*.5f;
            float r=Mathf.Sqrt(dx*dx+dy*dy);
            float alpha=chip?Mathf.Clamp01((51f-Mathf.Abs(dx)-Mathf.Abs(dy))*.8f):
                Mathf.Clamp01(r-50f)*Mathf.Clamp01(60f-r);
            if(arc)alpha*=Mathf.Clamp01((57f-Mathf.Abs(Mathf.Atan2(dy,dx)*Mathf.Rad2Deg))*.8f);
            pixels[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255f));
        }
        tex.SetPixels32(pixels);tex.Apply(false,false);
        return Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
    }
    private void OnEnable(){SceneManager.activeSceneChanged+=SceneChanged;}
    private void OnDisable(){SceneManager.activeSceneChanged-=SceneChanged;}
    private void SceneChanged(Scene oldScene,Scene newScene){Clear();}
    private void Clear()
    {
        foreach(var p in pulses)
            if(p!=null&&p.root!=null)p.root.gameObject.SetActive(false);
    }
    private void OnDestroy()
    {
        foreach(Sprite s in new[]{ringSprite,arcSprite,chipSprite})
            if(s!=null){DestroyOwned(s.texture);DestroyOwned(s);}
        if(instance==this)instance=null;
    }
    public static bool AllowsScene(string scene,bool pausedMenu,bool tutorialDialogue,bool results)
    {
        if(scene=="TitleScene"||scene=="SongSelectScene"||scene=="StoryScene")return true;
        if(scene=="Tutorial")return pausedMenu||tutorialDialogue||results;
        if(scene=="Mouse")return pausedMenu||results;
        return false;
    }
    private static bool CanShow()
    {
        if(!Application.isFocused||SceneLoadingTransition.IsLoading)return false;
        string scene=SceneManager.GetActiveScene().name;
        if(scene!="Mouse"&&scene!="Tutorial")return AllowsScene(scene,false,false,false);
        var cursor=FindObjectOfType<PinoMouseCursorUI>();
        bool paused=cursor!=null&&cursor.IsPaused&&!cursor.IsResumeCountingDown;
        var tutorial=scene=="Tutorial"?FindObjectOfType<MouseTutorialController>():null;
        bool dialogue=tutorial!=null&&tutorial.IsMenuClickSurface;
        bool results=GameObject.Find("ResultPanel_Runtime")!=null;
        return AllowsScene(scene,paused,dialogue,results);
    }
    private static bool FullEffects()
    {
        var save=SaveManager.Instance;
        return save==null||save.Data==null||save.Data.effectDisplay;
    }
    private static bool ReadClick(out Vector2 point)
    {
        point=Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var mouse=UnityEngine.InputSystem.Mouse.current;
        if(mouse!=null&&mouse.leftButton.wasPressedThisFrame){point=mouse.position.ReadValue();return true;}
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if(Input.GetMouseButtonDown(0)){point=Input.mousePosition;return true;}
#endif
        return false;
    }
    private void Update()
    {
        Vector2 screen;
        bool click=ReadClick(out screen),active=false;
        foreach(var p in pulses)
            if(p!=null&&p.root!=null&&p.root.gameObject.activeSelf){active=true;break;}
        if(!click&&!active)return;
        // A click that launched a transition finishes underneath the
        // incoming cover. New clicks cannot leak into the next scene.
        if(SceneLoadingTransition.IsLoading)
        {
            if(!SceneLoadingTransition.IsCovering||!Application.isFocused)
            {
                if(active)Clear();
                return;
            }
            click=false;
        }
        else if(!CanShow()){if(active)Clear();return;}
        if(click)ShowAtScreenPoint(screen,FullEffects());
        for(int i=0;i<Capacity;i++)
        {
            var p=pulses[i];
            if(p==null||p.root==null||!p.root.gameObject.activeSelf)continue;
            if(!IsUsable(p))
            {
                p.root.gameObject.SetActive(false);
                continue;
            }
            Draw(p);
            p.age+=Time.unscaledDeltaTime;
            if(p.age>=Duration)p.root.gameObject.SetActive(false);
        }
    }
    // Shared by real input and render-path regression tests.
    public void ShowAtScreenPoint(Vector2 screen,bool full)
    {
        if(!EnsureResources())return;
        Vector2 local;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,screen,null,out local))return;
        int index=next;
        next=(next+1)%Capacity;
        var p=EnsurePulse(index);
        if(p==null||p.root==null)return;
        p.root.anchoredPosition=local;
        p.root.SetAsLastSibling();
        p.age=0f;p.full=full;
        p.root.gameObject.SetActive(true);
        Draw(p);
    }
    private static void Draw(Pulse p)
    {
        float t=Mathf.Clamp01(p.age/Duration),e=1f-Mathf.Pow(1f-t,3f);
        float fade=1f-Mathf.SmoothStep(0f,1f,t);
        float size=Mathf.Lerp(28f,p.full?96f:70f,e);
        Color ink=new Color(.15f,.10f,.23f,.90f*fade);
        Color cream=new Color(1f,.96f,.88f,fade);
        Color lilac=new Color(.84f,.72f,1f,.94f*fade);
        Set(p.dark,size+5f,Vector2.zero,0f,ink,true);
        Set(p.ring,size,Vector2.zero,0f,cream,true);
        Set(p.core,Mathf.Lerp(13f,2f,t),Vector2.zero,45f,lilac,t<.65f);
        Set(p.arcA,size*1.17f,Vector2.zero,25f+e*28f,lilac,p.full);
        Set(p.arcB,size*1.17f,Vector2.zero,205f+e*28f,lilac,p.full);
        for(int i=0;i<4;i++)
        {
            float angle=(45f+90f*i)*Mathf.Deg2Rad;
            Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            Set(p.chips[i],Mathf.Lerp(i%2==0?12f:8f,2f,t),dir*Mathf.Lerp(19f,53f,e),
                i*45f, i%2==0?cream:lilac,p.full);
        }
    }
    private static void Set(Image img,float size,Vector2 pos,float rotation,Color color,bool visible)
    {
        img.enabled=visible;
        if(!visible)return;
        img.rectTransform.sizeDelta=Vector2.one*size;
        img.rectTransform.anchoredPosition=pos;
        img.rectTransform.localRotation=Quaternion.Euler(0,0,rotation);
        img.color=color;
    }
}
