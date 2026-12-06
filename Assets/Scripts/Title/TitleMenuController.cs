using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using TMPro;

public class TitleMenuController : MonoBehaviour
{
    [Header("메인 메뉴 버튼")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitButton;

    [Header("설정 창")]
    [SerializeField] private GameObject settingsPanel;

    [Header("나가기 확인 창")]
    [SerializeField] private ExitConfirmController exitConfirmController;

    [Header("씬")]
    [SerializeField] private string songSelectSceneName = "SongSelectScene";

    [Header("Title BGM")]
    [SerializeField] private AudioClip mainBgm;

    private AudioSource titleMusic;
    internal AudioSource PreviewMusic => titleMusic;
    private float titleMusicFade;
    // A title scene without an intro remains playable. The authored intro
    // registers its gate in Awake, before either component's Start runs.
    private bool titleIntroComplete=true;
    internal void SetTitleIntroComplete(bool complete)=>titleIntroComplete=complete;
    private bool practiceMusicDucked;
    private float practiceMusicGain=1f;
    public const float PracticeMusicDuckGain=.08f;
    internal void SetPracticeMusicDuck(bool active)=>practiceMusicDucked=active;
    private Button[] menuButtons;

    private int currentIndex = 0;
    private bool settingsOpened = false;
    private bool inputEnabled = true;
    public bool CanFloatLogo => inputEnabled && !settingsOpened && !SceneLoadingTransition.IsLoading;

    private void Awake()
    {
        menuButtons = new Button[]
        {
            startButton,
            settingsButton,
            exitButton
        };

        // A scene saved during the earlier four-row story experiment may
        // still contain its old button. Story access now belongs to SongSelect.
        var menuRoot=startButton!=null?startButton.transform.parent:null;
        if(menuRoot!=null)
        {
            var obsolete=menuRoot.Find("StoryButton");
            if(obsolete!=null) obsolete.gameObject.SetActive(false);
        }
        SetMenuCaption(startButton,"게임 시작");
        SetMenuCaption(settingsButton,"설정");
        SetMenuCaption(exitButton,"종료");

        if (startButton != null)
        {
            startButton.onClick.AddListener(
                StartGame
            );
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.AddListener(
                OpenSettings
            );
        }

        if (exitButton != null)
        {
            exitButton.onClick.AddListener(
                OpenExitConfirm
            );
        }

        for (int i = 0; i < menuButtons.Length; i++)
        {
            AddPointerEnterEvent(
                menuButtons[i],
                i
            );
        }

        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
        RefreshMenuInteractability();
        ApplyMenuSelection();
        // The authored static title/settings captions are registered once, not polled.
        foreach(var root in gameObject.scene.GetRootGameObjects()) RuruLocale.BindRoot(root.transform);
    }

    private static void SetMenuCaption(Button button,string caption)
    {
        if(button==null)return;
        var label=button.GetComponentInChildren<TMP_Text>(true);
        if(label==null)return;
        RuruConsoleUI.EnsureGlyphs(label.font,caption);
        label.text=caption;
    }

    private void RefreshMenuInteractability()
    {
        if (menuButtons == null) return;
        foreach (Button button in menuButtons)
            if (button != null)
                button.interactable = inputEnabled && !settingsOpened;
    }

    private void Start()
    {
        currentIndex = 0;
        PrepareTitleMusic();
        UpdateTitleMusic();

        if (inputEnabled)
        {
            SelectCurrentButton();
        }
        else ApplyMenuSelection();
    }

    private void PrepareTitleMusic()
    {
        if(mainBgm==null||titleMusic!=null)return;
        titleMusic=gameObject.AddComponent<AudioSource>();
        titleMusic.playOnAwake=false;
        titleMusic.loop=true;
        titleMusic.spatialBlend=0f;
        titleMusic.priority=32;
        titleMusic.clip=mainBgm;
        titleMusic.volume=0f;
    }

    public static float TitleMusicGain(float master,float music,float fade)
        =>RuruMusicMix.UserGain(master,music)*Mathf.Clamp01(fade);

    public static bool TitleMusicVisible(bool introComplete,bool loading,bool revealing)
        =>introComplete&&(!loading||revealing);

    private void UpdateTitleMusic()
    {
        if(titleMusic==null)return;
        bool visible=TitleMusicVisible(titleIntroComplete,SceneLoadingTransition.IsLoading,
            SceneLoadingTransition.IsRevealing);
        if(visible&&!titleMusic.isPlaying)
            titleMusic.Play();
        titleMusicFade=Mathf.MoveTowards(titleMusicFade,visible?1f:0f,
            Time.unscaledDeltaTime/.22f);
        var save=SaveManager.Instance;
        float master=save!=null&&save.Data!=null?save.Data.masterVolume:1f;
        float music=save!=null&&save.Data!=null?save.Data.musicVolume:1f;
        practiceMusicGain=Mathf.MoveTowards(practiceMusicGain,practiceMusicDucked?PracticeMusicDuckGain:1f,
            Time.unscaledDeltaTime/.15f);
        titleMusic.volume=TitleMusicGain(master,music,titleMusicFade)*RuruMusicMix.ClipGain(titleMusic.clip)*practiceMusicGain;
    }

    private void OnDisable()
    {
        if(titleMusic!=null)titleMusic.Stop();
        titleMusicFade=0f;
        practiceMusicDucked=false;practiceMusicGain=1f;
    }

    private void Update()
    {
        // Audio settings remain responsive even while menu input is locked.
        UpdateTitleMusic();
        if (!inputEnabled || SceneLoadingTransition.IsLoading)
        {
            return;
        }

        if (settingsOpened)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseSettings();
            }

            return;
        }

        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            MoveSelection(-1);
        }

        if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            MoveSelection(1);
        }

        if (
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter)
        )
        {
            PressCurrentButton();
        }
    }

    private void MoveSelection(int direction)
    {
        if (
            menuButtons == null ||
            menuButtons.Length == 0
        )
        {
            return;
        }

        currentIndex += direction;

        if (currentIndex < 0)
        {
            currentIndex =
                menuButtons.Length - 1;
        }
        else if (
            currentIndex >=
            menuButtons.Length
        )
        {
            currentIndex = 0;
        }

        SelectCurrentButton();
    }

    private void SelectCurrentButton()
    {
        if (!inputEnabled || settingsOpened || SceneLoadingTransition.IsLoading)
        {
            return;
        }

        if (
            menuButtons == null ||
            menuButtons.Length == 0
        )
        {
            return;
        }

        if (
            currentIndex < 0 ||
            currentIndex >= menuButtons.Length
        )
        {
            return;
        }

        Button button =
            menuButtons[currentIndex];

        if (button == null || !button.IsInteractable())
        {
            return;
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(
                button.gameObject
            );
        }

        ApplyMenuSelection();
    }

    // The menu owns one persistent visual selection, independent of
    // EventSystem focus and interactability (including modal input locks).
    private void ApplyMenuSelection()
    {
        if(menuButtons==null||menuButtons.Length==0)return;
        currentIndex=Mathf.Clamp(currentIndex,0,menuButtons.Length-1);
        if(menuButtons[currentIndex]==null||!menuButtons[currentIndex].gameObject.activeInHierarchy)
        {
            for(int n=0;n<menuButtons.Length;n++)
                if(menuButtons[n]!=null&&menuButtons[n].gameObject.activeInHierarchy)
                {currentIndex=n;break;}
        }
        for(int n=0;n<menuButtons.Length;n++)
        {
            var item=menuButtons[n];
            if(item==null)continue;
            var animation=item.GetComponent<TitleButtonAnimation>();
            if(animation!=null)animation.SetMenuSelection(n==currentIndex);
        }
    }

    private void LateUpdate()
    {
        // Accept ordinary keyboard/controller focus only when it is another
        // valid title button. A null or modal focus never clears selection.
        if(inputEnabled&&!settingsOpened&&!SceneLoadingTransition.IsLoading&&EventSystem.current!=null&&menuButtons!=null)
        {
            var focused=EventSystem.current.currentSelectedGameObject;
            for(int n=0;n<menuButtons.Length;n++)
                if(menuButtons[n]!=null&&menuButtons[n].gameObject==focused&&menuButtons[n].IsInteractable())
                {currentIndex=n;break;}
        }
        ApplyMenuSelection();
    }

    private void KeepActionSelection(Button accepted)
    {
        if (accepted == null || menuButtons == null) return;
        for(int n=0;n<menuButtons.Length;n++)
            if(menuButtons[n]==accepted){currentIndex=n;break;}
        ApplyMenuSelection();
    }

    private void PressCurrentButton()
    {
        if (!inputEnabled)
        {
            return;
        }

        if (
            currentIndex < 0 ||
            currentIndex >= menuButtons.Length
        )
        {
            return;
        }

        Button button =
            menuButtons[currentIndex];

        if (
            button == null ||
            !button.IsInteractable()
        )
        {
            return;
        }

        var animation = button.GetComponent<TitleButtonAnimation>();
        if (animation != null) animation.PlaySubmitFeedback();
        button.onClick.Invoke();
    }

    private void AddPointerEnterEvent(
        Button button,
        int index
    )
    {
        if (button == null)
        {
            return;
        }

        EventTrigger eventTrigger =
            button.GetComponent<EventTrigger>();

        if (eventTrigger == null)
        {
            eventTrigger =
                button.gameObject
                    .AddComponent<EventTrigger>();
        }

        if (eventTrigger.triggers == null)
        {
            eventTrigger.triggers =
                new List<EventTrigger.Entry>();
        }

        EventTrigger.Entry entry =
            new EventTrigger.Entry
            {
                eventID =
                    EventTriggerType.PointerEnter
            };

        entry.callback.AddListener(
            (data) =>
            {
                if (
                    !inputEnabled ||
                    settingsOpened ||
                    SceneLoadingTransition.IsLoading ||
                    !button.IsInteractable()
                )
                {
                    return;
                }

                currentIndex =
                    index;

                SelectCurrentButton();
            }
        );

        eventTrigger.triggers.Add(
            entry
        );
    }

    public void SetInputEnabled(
        bool enabled
    )
    {
        inputEnabled =
            enabled;
        RefreshMenuInteractability();

        if (!enabled)
        {
            if (EventSystem.current != null)
            {
                EventSystem.current
                    .SetSelectedGameObject(null);
            }
        }
    }

    public void SelectStartButton()
    {
        currentIndex = 0;
        SelectCurrentButton();

        ApplyMenuSelection();
    }

    public void StartGame()
    {
        if (!inputEnabled || settingsOpened || SceneLoadingTransition.IsLoading)
        {
            return;
        }

        if (
            string.IsNullOrEmpty(
                songSelectSceneName
            )
        )
        {
            Debug.LogWarning(
                "Song Select 씬 이름이 설정되지 않았습니다."
            );

            return;
        }

        // First entry is the dedicated, playable tutorial. Once completed,
        // the same Start button opens the normal song list.
        SaveManager save = SaveManager.Instance;
        bool needsTutorial = save == null || save.Data == null ||
            (!save.Data.tutorialCompleted && !save.Data.tutorialSkipped);
        string destination = needsTutorial ? "Tutorial" : songSelectSceneName;
        bool loaded = needsTutorial
            ? StoryFlow.Load(StoryTrigger.BeforeTutorial, destination)
            : SceneLoadingTransition.Load(destination);
        if (loaded)
        {
            KeepActionSelection(startButton);
            SetInputEnabled(false);
        }
    }

    public void OpenSettings()
    {
        if (!inputEnabled || settingsOpened || SceneLoadingTransition.IsLoading)
        {
            return;
        }

        if (settingsPanel == null)
        {
            Debug.Log(
                "Settings Panel이 연결되지 않았습니다."
            );

            return;
        }

        KeepActionSelection(settingsButton);
        settingsOpened = true;
        RefreshMenuInteractability();

        RuruMenuFade.Open(settingsPanel);

        if (EventSystem.current != null)
        {
            EventSystem.current
                .SetSelectedGameObject(null);
        }
    }

    public void CloseSettings()
    {
        if (settingsPanel == null || !settingsOpened || RuruMenuFade.IsClosing(settingsPanel))
            return;
        var pop=settingsPanel.GetComponentInChildren<RuruSettingsPopLayout>(true);
        if(pop!=null&&pop.TryDismissPopup())return;
        RuruMenuFade.Close(settingsPanel,()=>{
            settingsOpened = false;
            RefreshMenuInteractability();
            currentIndex = 1;
            SelectCurrentButton();
        });
    }

    // =========================================================
    // Exit
    // =========================================================

    public void OpenExitConfirm()
    {
        if (!inputEnabled || settingsOpened || SceneLoadingTransition.IsLoading)
        {
            return;
        }

        if (exitConfirmController == null)
        {
            Debug.LogWarning(
                "ExitConfirmController가 연결되지 않았습니다."
            );

            return;
        }

        // 뒤의 타이틀 메뉴 입력 정지 (선택된 버튼의 시각 강조는 유지)
        KeepActionSelection(exitButton);
        SetInputEnabled(false);

        exitConfirmController
            .OpenConfirmFromTitle(this);
    }

    public void RestoreAfterExitCancel()
    {
        SetInputEnabled(true);

        currentIndex = 2;

        SelectCurrentButton();
    }
}