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

    private const string CreditsSource = "게임 기획 / 프로그래밍 / 아트·UI\n서우현\n\n음악\n제작 정보 확인 중\n\n사용 폰트\nPaperlogy\nM PLUS 1p Bold\nCopyright 2016 The M+ Project Authors\nSIL Open Font License 1.1";
    private const string InfoSource = "게임 버전\nv0.1.0\n\n사용 폰트\nPaperlogy / M PLUS 1p Bold\n\n라이선스\n외부 리소스 정보는 확인 중";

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
            if(!label.text.StartsWith("게임 버전\n") && !label.text.StartsWith("게임 버전\r\n"))continue;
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
            creditsPanel.SetActive(true);
        }
    }

    private void CloseCredits()
    {
        if (creditsPanel != null)
        {
            creditsPanel.SetActive(false);
        }
    }
}