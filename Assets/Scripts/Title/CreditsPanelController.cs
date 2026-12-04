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
            creditsPanel.SetActive(false);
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
            var content=creditsPanel.transform.Find("Content")?.GetComponent<TMP_Text>();
            const string attribution="M PLUS 1p Bold — SIL Open Font License 1.1 (The M+ Project Authors, 2016)";
            if(content!=null&&!content.text.Contains(attribution)) content.text+="\n\n"+attribution;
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