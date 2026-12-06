using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    // =========================================================
    // Display Mode
    // =========================================================

    public const int WINDOW_MODE_FULLSCREEN = 0;
    public const int WINDOW_MODE_BORDERLESS = 1;
    public const int WINDOW_MODE_WINDOWED = 2;

    // -1 = 현재 모니터 네이티브 해상도
    public const int RESOLUTION_NATIVE = -1;

    [Serializable]
    public class SongBestRecord
    {
        public string songId;
        public int bestScore;
        public int bestCombo;
    }

    [Serializable]
    public class SaveData
    {
        // =====================================================
        // GAME
        // =====================================================

        public int judgeOffset = 0;
        public float noteSpeed = 5f;
        public float brightness = 100f;
        public bool effectDisplay = true;
        public bool fastLateDisplay = true;
        public float comboOpacity = .25f;
        // 0 Korean, 1 English, 2 Japanese. Old JSON defaults to Korean.
        public int interfaceLanguage = 0;

        // =====================================================
        // AUDIO
        // =====================================================

        public float masterVolume = 1f;
        public float musicVolume = 1f;
        public float sfxVolume = 1f;
        public float hitSoundVolume = 1f;

        // =====================================================
        // DISPLAY
        // =====================================================

        // 0 = Fullscreen
        // 1 = Borderless Window
        // 2 = Windowed
        public int windowMode =
            WINDOW_MODE_BORDERLESS;

        // -1 = 모니터 네이티브 해상도
        // 0 이상 = 해상도 Dropdown Index
        public int resolutionIndex =
            RESOLUTION_NATIVE;

        // 기존 코드 호환용
        // Borderless도 화면 전체를 사용하므로 true
        public bool fullscreen = true;

        public bool vSync = false;

        public int targetFrameRate = 120;

        // Per-song rhythm records, serialized with JsonUtility.
        // Persist the first-play story/tutorial without blocking song records.
        public bool tutorialCompleted = false;
        // Explicit opt-out is not a successful practice record.
        public bool tutorialSkipped = false;
        public List<string> completedStoryIds = new List<string>();

        public List<SongBestRecord> songBestRecords = new List<SongBestRecord>();
    }

    public SaveData Data { get; private set; }
    public static bool FastLateDisplayEnabled => Instance == null || Instance.Data == null || Instance.Data.fastLateDisplay;

    private string savePath;

    // The same executable is distributed in all three language packages.
    // The package marker is read only for the initial/default language.
    public const string DownloadLanguageFile="RuruInBeat.language";
    public static int ParseDownloadLanguage(string value)
    {
        switch((value??string.Empty).Trim().ToLowerInvariant())
        {
            case "en":return 1;
            case "ja":return 2;
            case "ko":
            default:return 0;
        }
    }

    public static int ReadDownloadLanguage(string dataDirectory)
    {
        try
        {
            if(string.IsNullOrWhiteSpace(dataDirectory))return 0;
            string parent=Path.GetDirectoryName(Path.GetFullPath(dataDirectory));
            if(string.IsNullOrEmpty(parent))return 0;
            string marker=Path.Combine(parent,DownloadLanguageFile);
            return File.Exists(marker)?ParseDownloadLanguage(File.ReadAllText(marker)):0;
        }
        catch(Exception){return 0;}
    }

    public static int DownloadDefaultLanguage
    {
        get
        {
#if UNITY_EDITOR
            return 0;
#else
            return ReadDownloadLanguage(Application.dataPath);
#endif
        }
    }

    public static SaveData CreateFirstSave(int language)
        =>new SaveData{interfaceLanguage=language>=0&&language<=2?language:0};

    // =========================================================
    // Auto Create
    // =========================================================

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.BeforeSceneLoad
    )]
    private static void CreateAutomatically()
    {
        if (Instance != null)
            return;

        SaveManager existing =
            FindFirstObjectByType<SaveManager>();

        if (existing != null)
        {
            Instance = existing;
            return;
        }

        GameObject obj =
            new GameObject(
                "SaveManager"
            );

        obj.AddComponent<SaveManager>();
    }

    // =========================================================
    // Awake
    // =========================================================

    private void Awake()
    {
        if (
            Instance != null &&
            Instance != this
        )
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(
            gameObject
        );

        savePath =
            Path.Combine(
                Application.persistentDataPath,
                "save.json"
            );

        Load();
    }

    // =========================================================
    // Save
    // =========================================================

    public void Save()
    {
#if UNITY_EDITOR
        // QA sessions are read-only on disk, including settings, tutorial
        // completion, story progress, focus loss and application exit.
        if (RuruEditorQARunner.Active) return;
#endif
        if (Data == null)
        {
            Data =
                new SaveData();
        }

        try
        {
            string json =
                JsonUtility.ToJson(
                    Data,
                    true
                );

            File.WriteAllText(
                savePath,
                json
            );
        }
        catch (Exception e)
        {
            Debug.LogError(
                "SaveManager 저장 실패: " +
                e.Message
            );
        }
    }

    // =========================================================
    // Load
    // =========================================================

    public void Load()
    {
        if (!File.Exists(savePath))
        {
            Data=CreateFirstSave(DownloadDefaultLanguage);

            Save();

            return;
        }

        try
        {
            string json =
                File.ReadAllText(
                    savePath
                );

            Data =
                JsonUtility.FromJson<SaveData>(
                    json
                );

            if (Data == null)
            {
                Data =
                    new SaveData();
            }

            if (!json.Contains("\"fastLateDisplay\"")) Data.fastLateDisplay=true;
            if (!json.Contains("\"comboOpacity\"")) Data.comboOpacity=.25f;
            Data.comboOpacity=float.IsNaN(Data.comboOpacity) ? .25f : Mathf.Clamp01(Data.comboOpacity);
            if (Data.interfaceLanguage < 0 || Data.interfaceLanguage > 2) Data.interfaceLanguage = 0;

            if (Data.songBestRecords == null)
                Data.songBestRecords = new List<SongBestRecord>();

            // =============================================
            // GAME
            // =============================================

            Data.judgeOffset = Mathf.Clamp(
                Data.judgeOffset, -150, 150
            );

            Data.noteSpeed =
                Mathf.Clamp(
                    Data.noteSpeed,
                    1f,
                    10f
                );

            Data.brightness =
                Mathf.Clamp(
                    Data.brightness,
                    0f,
                    100f
                );

            // =============================================
            // DISPLAY
            // =============================================

            Data.windowMode =
                Mathf.Clamp(
                    Data.windowMode,
                    WINDOW_MODE_FULLSCREEN,
                    WINDOW_MODE_WINDOWED
                );

            // -1은 네이티브 해상도이므로 허용
            if (Data.resolutionIndex < RESOLUTION_NATIVE)
            {
                Data.resolutionIndex =
                    RESOLUTION_NATIVE;
            }

            // 지원 해상도 인덱스가 현재 0~4라면
            // 그 이상은 네이티브로 복구
            if (Data.resolutionIndex > 4)
            {
                Data.resolutionIndex =
                    RESOLUTION_NATIVE;
            }

            // FPS 허용값 보정
            switch (Data.targetFrameRate)
            {
                case 60:
                case 120:
                case 144:
                case 240:
                case -1:
                    break;

                default:
                    Data.targetFrameRate = 120;
                    break;
            }

            // Borderless / Fullscreen은
            // 기존 fullscreen bool과도 동기화
            Data.fullscreen =
                Data.windowMode !=
                WINDOW_MODE_WINDOWED;
        }
        catch (Exception e)
        {
            Debug.LogError(
                "SaveManager 불러오기 실패: " +
                e.Message
            );

            Data =
                new SaveData();
        }
    }

    // =========================================================
    // Rhythm-song records (no art or prefab dependencies)
    // =========================================================

    public int GetBestScore(string songId)
    {
        if (Data == null || Data.songBestRecords == null ||
            string.IsNullOrEmpty(songId)) return 0;
        foreach (SongBestRecord record in Data.songBestRecords)
            if (record != null && record.songId == songId)
                return Mathf.Clamp(record.bestScore, 0, 1000000);
        return 0;
    }

    public bool RecordClearedSong(string songId, int score, int maxCombo)
    {
        // Failed songs must never overwrite a clear record.
        if (string.IsNullOrEmpty(songId) || score < 600000) return false;
        if (Data == null) Data = new SaveData();
        if (Data.songBestRecords == null)
            Data.songBestRecords = new List<SongBestRecord>();

        SongBestRecord entry = null;
        foreach (SongBestRecord record in Data.songBestRecords)
        {
            if (record != null && record.songId == songId)
            {
                entry = record;
                break;
            }
        }
        bool firstClear = entry == null;
        if (firstClear)
        {
            entry = new SongBestRecord { songId = songId };
            Data.songBestRecords.Add(entry);
        }

        int oldScore = entry.bestScore;
        int oldCombo = entry.bestCombo;
        entry.bestScore = Mathf.Max(entry.bestScore, Mathf.Clamp(score, 0, 1000000));
        entry.bestCombo = Mathf.Max(entry.bestCombo, Mathf.Max(0, maxCombo));
        if (firstClear || entry.bestScore != oldScore || entry.bestCombo != oldCombo)
            Save();  // Combo-only records must persist too.
        return firstClear || entry.bestScore != oldScore;
    }

    // =========================================================
    // Manual Save
    // =========================================================

    public void SaveNow()
    {
        Save();
    }

    // =========================================================
    // Application
    // =========================================================

    private void OnApplicationPause(
        bool pauseStatus
    )
    {
        if (pauseStatus)
        {
            Save();
        }
    }

    private void OnApplicationQuit()
    {
        Save();
    }
}