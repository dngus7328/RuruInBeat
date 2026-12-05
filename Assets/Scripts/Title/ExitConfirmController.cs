using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class ExitConfirmController : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;

    [Header("Popup")]
    [SerializeField] private GameObject confirmPanel;
    [SerializeField] private TMP_Text messageText;

    private TitleMenuController titleMenuController;

    private void Awake()
    {
        if (yesButton != null)
        {
            yesButton.onClick.AddListener(
                ConfirmExit
            );
        }

        if (noButton != null)
        {
            noButton.onClick.AddListener(
                CloseConfirm
            );
        }

        if (confirmPanel != null)
        {
            StylePopup();
            confirmPanel.SetActive(false);
        }
    }

    private void StylePopup()
    {
        var root=(RectTransform)confirmPanel.transform;
        Image scrim=null,frame=null;
        foreach(Transform child in root)
        {
            var image=child.GetComponent<Image>();
            var rt=child as RectTransform;
            if(image==null||rt==null||child.GetComponent<Button>()!=null)continue;
            if(rt.anchorMin==Vector2.zero&&rt.anchorMax==Vector2.one) scrim=image;
            else if(rt.anchorMin==rt.anchorMax&&(child.name=="Image"||child.name=="ConfirmFrame")) frame=image;
        }
        var art=RuruSettingsPopLayout.Asset("01_ConfirmPanel");
        if(scrim==null||frame==null||art==null)
        {
            Debug.LogError("[ExitConfirm] Missing scrim, frame or confirmation art.",this);
            return;
        }
        scrim.gameObject.name="ModalScrim";
        scrim.rectTransform.anchorMin=Vector2.zero;
        scrim.rectTransform.anchorMax=Vector2.one;
        scrim.rectTransform.offsetMin=Vector2.zero;
        scrim.rectTransform.offsetMax=Vector2.zero;
        scrim.sprite=null;scrim.overrideSprite=null;scrim.material=null;
        scrim.type=Image.Type.Simple;scrim.color=new Color(.10f,.06f,.16f,.65f);
        scrim.enabled=true;scrim.raycastTarget=true;scrim.raycastPadding=Vector4.zero;
        scrim.transform.SetAsFirstSibling();
        frame.gameObject.name="ConfirmFrame";
        frame.sprite=art;frame.overrideSprite=null;frame.material=null;
        frame.type=Image.Type.Simple;frame.color=Color.white;frame.preserveAspect=true;
        frame.enabled=true;frame.raycastTarget=false;
        Center(frame.rectTransform,0,0,840,840*art.rect.height/art.rect.width);
        frame.transform.SetSiblingIndex(1);
        CompactChoice(yesButton,-170);CompactChoice(noButton,170);
        if(messageText!=null)
        {
            Center(messageText.rectTransform,0,22,692,114);
            messageText.font=RuruConsoleUI.Font();messageText.color=RuruConsoleUI.Ink;
            messageText.alignment=TextAlignmentOptions.Center;messageText.margin=Vector4.zero;
            messageText.enableWordWrapping=true;messageText.enableAutoSizing=true;
            messageText.fontSizeMin=24;messageText.fontSizeMax=34;
            messageText.overflowMode=TextOverflowModes.Overflow;
            messageText.raycastTarget=false;messageText.transform.SetAsLastSibling();
        }
        StyleChoice(yesButton,false);StyleChoice(noButton,true);
        PositionChoice(yesButton,-170);PositionChoice(noButton,170);
    }
    private static void Center(RectTransform rt,float x,float y,float w,float h)
    {
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.localScale=Vector3.one;
        rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(w,h);
    }
    private static void PositionChoice(Button button,float x)
    {
        if(button==null)return;
        var face=button.targetGraphic as Image;
        var sprite=face!=null?face.sprite:null;
        Center((RectTransform)button.transform,x,-100,280,sprite!=null?280*sprite.rect.height/sprite.rect.width:80);
        if(face!=null)
        {
            face.material=null;face.preserveAspect=true;face.color=Color.white;
            face.CrossFadeColor(Color.white,0,true,true);
        }
        foreach(var label in button.GetComponentsInChildren<TMP_Text>(true))
        {
            RuruConsoleUI.StyleActionCaption(label,32f);
            label.rectTransform.anchorMin=new Vector2(.12f,.12f);
            label.rectTransform.anchorMax=new Vector2(.81f,.88f);
            label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
        }
        button.transform.SetAsLastSibling();
    }

    public static void CompactPopup(Transform root,TMP_Text message,Button yes,Button no)
    {
        foreach(Transform child in root)
        {
            var rt=child as RectTransform;
            if(child.name=="Image"&&rt!=null&&rt.anchorMin==rt.anchorMax&&rt.sizeDelta.x>400f)
                rt.sizeDelta=new Vector2(680f,380f);
        }
        if(message!=null)
        {
            var rt=message.rectTransform;
            rt.sizeDelta=new Vector2(590f,112f);
            rt.anchoredPosition=new Vector2(0f,56f);
            message.enableWordWrapping=true;
            message.enableAutoSizing=true;
            message.fontSizeMin=24f;message.fontSizeMax=34f;
            message.overflowMode=TextOverflowModes.Overflow;
        }
        CompactChoice(yes,-126f);
        CompactChoice(no,126f);
    }

    private static void CompactChoice(Button button,float x)
    {
        if(button==null)return;
        var rt=button.transform as RectTransform;
        if(rt==null)return;
        rt.sizeDelta=new Vector2(224f,72f);
        rt.anchoredPosition=new Vector2(x,-78f);
        foreach(var label in button.GetComponentsInChildren<TMP_Text>(true))
        {
            var r=label.rectTransform;
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=new Vector2(12f,4f);r.offsetMax=new Vector2(-12f,-4f);
            label.enableWordWrapping=false;label.enableAutoSizing=true;
            label.fontSizeMin=22f;label.fontSizeMax=30f;
            label.overflowMode=TextOverflowModes.Overflow;
        }
    }

    private static void StyleChoice(Button button,bool primary)
    {
        if(button==null)return;
        var image=button.targetGraphic as Image;
        if(image!=null){image.sprite=RuruSettingsPopLayout.Asset(primary?"02_Action_Selected":"02_Action_Normal");image.type=Image.Type.Simple;image.color=Color.white;}
        foreach(var label in button.GetComponentsInChildren<TMP_Text>(true))
        {label.color=primary?RuruConsoleUI.Paper:RuruConsoleUI.Ink;RuruConsoleUI.StyleActionCaption(label,32f);}
        RuruSettingsButtonFeedback.Attach(button);
    }

    private void OnDestroy()
    {
        if (yesButton != null)
        {
            yesButton.onClick.RemoveListener(
                ConfirmExit
            );
        }

        if (noButton != null)
        {
            noButton.onClick.RemoveListener(
                CloseConfirm
            );
        }
    }

    private void Update()
    {
        if (
            confirmPanel == null ||
            !confirmPanel.activeSelf
        )
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseConfirm();
        }
    }

    // =========================================================
    // Open
    // =========================================================

    public void OpenConfirmFromTitle(
        TitleMenuController controller
    )
    {
        titleMenuController =
            controller;

        if (messageText != null)
        {
            RuruLocale.Bind(messageText,"정말 게임을 종료하시겠습니까?");
            if(yesButton!=null)RuruLocale.Bind(yesButton.GetComponentInChildren<TMP_Text>(true),"네");
            if(noButton!=null)RuruLocale.Bind(noButton.GetComponentInChildren<TMP_Text>(true),"아니오");
        }

        if (confirmPanel != null)
        {
            RuruMenuFade.Open(confirmPanel);
        }

        // 기본 선택 = 아니오
        if (
            EventSystem.current != null &&
            noButton != null
        )
        {
            EventSystem.current.SetSelectedGameObject(
                noButton.gameObject
            );
        }
    }

    // =========================================================
    // Close
    // =========================================================

    private void CloseConfirm()
    {
        if(RuruMenuFade.IsClosing(confirmPanel))return;
        RuruMenuFade.Close(confirmPanel,()=>{
            if(titleMenuController!=null)titleMenuController.RestoreAfterExitCancel();
            titleMenuController=null;
        });
    }

    // =========================================================
    // Exit
    // =========================================================

    private void ConfirmExit()
    {
        if(RuruMenuFade.IsClosing(confirmPanel))return;
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.SaveNow();
        }

#if UNITY_EDITOR

        EditorApplication.isPlaying =
            false;

#else

        Application.Quit();

#endif
    }
}