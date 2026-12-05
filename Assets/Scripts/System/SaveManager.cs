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

    private string savePath;
    // Do not rotate a damaged primary into the last usable backup.
    private bool preserveBackupOnNextSave;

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
            WriteSaveFile(savePath, Data, preserveBackupOnNextSave);
            preserveBackupOnNextSave = false;
        }
        catch (Exception e)
        {
            Debug.LogError(
                "SaveManager 저장 실패: " +
                e.Message
            );
        }
    }

    // Write beside the destination so the final replace stays on the same volume.
    // A failed write/replace never falls back to truncating the existing file.
    private static void WriteSaveFile(string path, SaveData data, bool preserveBackup)
    {
        string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                // After recovery, retain both the good backup and the damaged original.
                string backupPath = preserveBackup
                    ? path + ".corrupt-" + Guid.NewGuid().ToString("N")
                    : path + ".bak";
                File.Replace(temporaryPath, path, backupPath);
            }
            else
            {
                File.Move(temporaryPath, path);
            }
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("SaveManager temporary file cleanup failed: " + e.Message);
            }
        }
    }

    private static SaveData ReadSaveFile(string path)
    {
        string json = File.ReadAllText(path).Trim();
        if (!json.StartsWith("{", StringComparison.Ordinal) ||
            !json.EndsWith("}", StringComparison.Ordinal))
            throw new InvalidDataException("Expected a complete JSON object.");

        // Keep field initializers for keys absent in older save versions.
        var data = new SaveData();
        JsonUtility.FromJsonOverwrite(json, data);
        return data;
    }

    private static SaveData ReadSaveWithBackup(string path, out bool preserveBackup)
    {
        preserveBackup = false;
        try
        {
            return ReadSaveFile(path);
        }
        catch (Exception primaryError)
        {
            preserveBackup = true;
            try
            {
                SaveData recovered = ReadSaveFile(path + ".bak");
                Debug.LogWarning("SaveManager: recovered previous save. " + primaryError.Message);
                return recovered;
            }
            catch (Exception backupError)
            {
                Debug.LogError("SaveManager 불러오기 실패: " + primaryError.Message +
                    " / backup: " + backupError.Message);
                // Preserve the unreadable files on the next successful write.
                return new SaveData();
            }
        }
    }

    // =========================================================
    // Load
    // =========================================================

    public void Load()
    {
        if (!File.Exists(savePath) && !File.Exists(savePath + ".bak"))
        {
            Data = new SaveData();
            preserveBackupOnNextSave = false;
            Save();
            return;
        }

        try
        {
            Data = ReadSaveWithBackup(savePath, out preserveBackupOnNextSave);

            if (!json.Contains("\"comboOpacity\"")) Data.comboOpacity=.25f;
            Data.comboOpacity=float.IsNaN(Data.comboOpacity) ? .25f : Mathf.Clamp01(Data.comboOpacity);
            if (Data.interfaceLanguage < 0 || Data.interfaceLanguage > 2) Data.interfaceLanguage = 0;

            if (Data.songBestRecords == null)
                Data.songBestRecords = new List<SongBestRecord>();
            if (Data.completedStoryIds == null)
                Data.completedStoryIds = new List<string>();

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