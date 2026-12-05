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
        var root=confirmPanel.transform;
        // Keep the original listeners, modal and serialization. Replace only the face of the dialog.
        foreach(Transform child in root)
        {
            if(child.name!="Image")continue;
            var rt=child as RectTransform;
            var image=child.GetComponent<Image>();
            if(rt==null||image==null)continue;
            if(rt.anchorMin==rt.anchorMax && rt.sizeDelta.x>400f)
            {
                var art=Resources.Load<Sprite>("RuruArt/UI/DialogueSurface");
                if(art!=null){image.sprite=art;image.type=Image.Type.Simple;image.color=Color.white;}
            }
        }
        if(messageText!=null){messageText.color=RuruConsoleUI.Ink;messageText.font=RuruConsoleUI.Font();messageText.enableAutoSizing=true;messageText.fontSizeMin=20;messageText.fontSizeMax=36;}
        CompactPopup(confirmPanel.transform,messageText,yesButton,noButton);
        var panel=root.Find("Image")?.GetComponent<Image>();
        var sprite=RuruSettingsPopLayout.Asset("01_ConfirmPanel");
        if(panel!=null&&sprite!=null)
        {
            panel.sprite=sprite;panel.overrideSprite=null;panel.type=Image.Type.Simple;
            panel.color=Color.white;panel.preserveAspect=true;
            panel.rectTransform.sizeDelta=new Vector2(840,361.2f);
        }
        if(messageText!=null){messageText.rectTransform.sizeDelta=new Vector2(692,120);messageText.rectTransform.anchoredPosition=new Vector2(0,45);}
        StyleChoice(yesButton,false);StyleChoice(noButton,true);
        if(yesButton!=null){var rt=(RectTransform)yesButton.transform;rt.sizeDelta=new Vector2(280,80.33f);rt.anchoredPosition=new Vector2(-170,-90);}
        if(noButton!=null){var rt=(RectTransform)noButton.transform;rt.sizeDelta=new Vector2(280,80.33f);rt.anchoredPosition=new Vector2(170,-90);}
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
        {label.color=RuruConsoleUI.Ink;label.font=RuruConsoleUI.Font();label.enableAutoSizing=true;label.fontSizeMin=22;label.fontSizeMax=30;}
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