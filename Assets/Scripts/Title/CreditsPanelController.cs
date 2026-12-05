using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CreditsPanelController : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    [Header("Panel")]
    [SerializeField] private GameObject creditsPanel;

    private const string CreditsSource = "게임 기획 / 프로그래밍 / 아트·UI\n서우현\n\n제작 지원 및 판정 효과음\nChatGPT\n\n수록곡\nSuno\n\n외부 효과음\nPixabay\n\n사용 폰트\nPaperlogy / M PLUS 1p Bold";
    private const string InfoSource = "게임 버전\nv0.1.0\n\n사용 폰트\nPaperlogy / M PLUS 1p Bold\n\n라이선스\nSIL Open Font License 1.1\nPixabay Content License\n상세 정보: THIRD_PARTY_NOTICES.txt";

    private void Awake()
    {
        if (openButton != null)
        {
            openButton.onClick.AddListener(
                OpenCredits
            );
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(
                CloseCredits
            );
        }

        if (creditsPanel != null)
        {
            BindCredits();
            creditsPanel.SetActive(false);
        }
    }

    private void BindCredits()
    {
        if(creditsPanel==null)return;
        var content=creditsPanel.transform.Find("Content")?.GetComponent<TMP_Text>();
        if(content!=null)
        {
            content.enableAutoSizing=true;
            content.fontSizeMin=24f;
            content.fontSizeMax=36f;
            RuruLocale.Bind(content,CreditsSource);
        }
        var page=creditsPanel.transform.parent;
        if(page==null)return;
        foreach(var label in page.GetComponentsInChildren<TMP_Text>(true))
        {
            if(!label.text.StartsWith("게임 버전\n") && !label.text.StartsWith("게임 버전\r\n") &&
                label.text!=RuruLocale.TranslateFor(InfoSource,1) &&
                label.text!=RuruLocale.TranslateFor(InfoSource,2))continue;
            label.enableAutoSizing=true;
            label.fontSizeMin=24f;
            label.fontSizeMax=36f;
            RuruLocale.Bind(label,InfoSource);
        }
    }

    private void OnDestroy()
    {
        if (openButton != null)
        {
            openButton.onClick.RemoveListener(
                OpenCredits
            );
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(
                CloseCredits
            );
        }
    }

    private void OpenCredits()
    {
        if (creditsPanel != null)
        {
            BindCredits();
            RuruMenuFade.Open(creditsPanel);
        }
    }

    private void CloseCredits()
    {
        RuruMenuFade.Close(creditsPanel);
    }
}