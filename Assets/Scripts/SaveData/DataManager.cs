using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using StoryFlags; // EStoryFlag enum (구버전 호환용 오버로드에서만 사용)

// =====================================================================================
//  DataManager
//
//  역할은 두 가지뿐이다.
//   1) 설정(GameSettings)과 세이브(GameSaveData)를 파일로 읽고 쓴다.
//   2) 세이브 데이터를 바꾸는 "작은 입구"를 제공한다. (플래그 추가, 단서 추가, 해금 ...)
//
//  "지금 어느 항목을 재생할지", "시간대를 넘길지", "도장을 찍을지" 같은 진행 판단은
//  여기서 하지 않는다. 그건 StoryDirector 의 일이다. DataManager 는 상태를 들고 있을 뿐이다.
//
//  파일 위치: C:\Users\[user]\AppData\LocalLow\[company]\[product]\SaveData\
//    autosave.json        슬롯 0. 오토세이브. 항상 덮어쓴다. 로그에는 검은 글씨.
//    save_slot_01.json    슬롯 1~. 수동세이브. 로그에는 보라색 글씨. 자수정 해금 이후에만 가능.
//
//  오토세이브 = "이 기기에서 지금 이어 가고 있는 진행"
//    게임을 켜면 오토세이브를 읽어 현재 세이브로 삼는다. 그래서 메인메뉴에서도 해금 여부를 알 수 있다.
//    이 약속이 깨지지 않도록 진행을 갈아타는 순간마다 오토세이브를 맞춘다.
//      - 수동 슬롯을 불러오면  → 그 내용으로 오토세이브를 덮어쓴다 (LoadGameData)
//      - 새 게임을 시작하면    → 빈 진행으로 오토세이브를 덮어쓴다 (StoryDirector.StartNewGame)
// =====================================================================================

[Serializable]
public class GameSettings
{
    /// <summary>텍스트 출력 속도 배율의 범위. 1 이 기본 속도이고 클수록 빠르다. 설정 창의 슬라이더도 이 범위를 쓴다.</summary>
    public const float MinTextSpeedScale = 0.5f;
    public const float MaxTextSpeedScale = 3.0f;

    [SerializeField] private float _masterVolume = 1.0f;
    [SerializeField] private float _bgmVolume = 1.0f;
    [SerializeField] private float _sfxVolume = 1.0f;

    [Tooltip("대화창 배경의 투명도. 0 = 원래 모습, 1 = 배경이 완전히 사라짐 (글자는 그대로 보인다)")]
    [SerializeField] private float _textBoxTransparency = 0f;

    [Tooltip("텍스트 출력 속도 배율. 1 = 기본")]
    [SerializeField] private float _textSpeedScale = 1.0f;

    [Tooltip("전체화면 여부. 꺼져 있으면 아래 창 크기로 창 모드")]
    [SerializeField] private bool _fullScreen = true;

    [Tooltip("창 모드일 때의 창 크기. 전체화면인 동안에도 기억해 둔다")]
    [SerializeField] private int _windowWidth = 1280;
    [SerializeField] private int _windowHeight = 720;

    [Tooltip("언어 코드 (ko, en ...). 비어 있으면 고른 적이 없는 것이므로 Localization 의 시작 언어 규칙(시스템 언어)을 따른다")]
    [SerializeField] private string _localeCode = "";

    public float MasterVolume => _masterVolume;
    public float BgmVolume => _bgmVolume;
    public float SfxVolume => _sfxVolume;
    public float TextBoxTransparency => _textBoxTransparency;
    public float TextSpeedScale => _textSpeedScale;
    public bool FullScreen => _fullScreen;
    public int WindowWidth => _windowWidth;
    public int WindowHeight => _windowHeight;
    public string LocaleCode => _localeCode;

    public void SetMasterVolume(float volume) => _masterVolume = Mathf.Clamp01(volume);
    public void SetBgmVolume(float volume) => _bgmVolume = Mathf.Clamp01(volume);
    public void SetSfxVolume(float volume) => _sfxVolume = Mathf.Clamp01(volume);
    public void SetTextBoxTransparency(float transparency) => _textBoxTransparency = Mathf.Clamp01(transparency);
    public void SetTextSpeedScale(float scale) => _textSpeedScale = Mathf.Clamp(scale, MinTextSpeedScale, MaxTextSpeedScale);
    public void SetFullScreen(bool fullScreen) => _fullScreen = fullScreen;

    public void SetWindowSize(int width, int height)
    {
        _windowWidth = Mathf.Max(640, width);
        _windowHeight = Mathf.Max(360, height);
    }

    public void SetLocaleCode(string localeCode) => _localeCode = localeCode ?? "";

    /// <summary>손으로 고친 파일이나 구버전 파일에서 범위를 벗어난 값을 바로잡는다.</summary>
    public void Sanitize()
    {
        SetMasterVolume(_masterVolume);
        SetBgmVolume(_bgmVolume);
        SetSfxVolume(_sfxVolume);
        SetTextBoxTransparency(_textBoxTransparency);
        SetTextSpeedScale(_textSpeedScale);
        SetWindowSize(_windowWidth, _windowHeight);
        SetLocaleCode(_localeCode);
    }
}

/// <summary>
/// 세이브 로그 UI 가 한 줄을 그리는 데 필요한 최소 정보. 파일 전체를 읽지 않고 meta 만 꺼낸 것.
/// </summary>
public struct SaveSlotInfo
{
    public int slotIndex;
    public SaveMeta meta;           // null 이면 빈 슬롯
    public ProgressCursor cursor;   // 라벨("챕터 1 · 3일차 · 오후")의 재료. UI 가 현재 언어로 조립한다
    public bool IsEmpty => meta == null;
    public bool IsAutoSave => slotIndex == StoryIds.Slot.AutoSave;
}

public class DataManager : Singleton<DataManager>
{
    [Header("현재 상태 (디버그 확인용)")]
    [SerializeField] private GameSaveData currentSaveData = null;
    [SerializeField] private GameSettings currentSettings = new GameSettings();

    [Header("규칙")]
    [Tooltip("켜면 자수정 해금 전에는 수동세이브를 막는다. 테스트 중에는 꺼도 된다")]
    [SerializeField] private bool enforceUnlockRules = true;

    [Tooltip("수동세이브 슬롯 개수 (1 ~ N). 세이브 로그 UI 가 보여 줄 수 있는 수")]
    [SerializeField] private int manualSlotCount = 3;

    [Tooltip("켜면 게임을 켤 때 오토세이브를 읽어 현재 세이브로 삼는다. 씬을 바로 실행하는 테스트에서 매번 빈 세이브로 시작하고 싶으면 꺼도 된다")]
    [SerializeField] private bool loadAutoSaveOnBoot = true;

    /// <summary>
    /// 해금 상태가 달라졌을 수 있다. 해금이 새로 추가됐을 때와 현재 세이브가 통째로 바뀌었을 때(부팅, 불러오기, 새 게임) 불린다.
    /// 해금에 따라 모습이 달라지는 UI(UnlockGate 등)가 구독한다.
    /// </summary>
    public static event Action UnlocksChanged;

    private string saveDataFolderPath => Path.Combine(Application.persistentDataPath, "SaveData");
    private string settingsFolderPath => Path.Combine(Application.persistentDataPath, "Settings");

    // 플레이 시간 누적용. 로드 시점의 누적값 + 그 이후 흐른 실시간.
    private float _playTimeAtLoad = 0f;
    private float _sessionStartRealtime = 0f;

    public GameSaveData CurrentSaveData => currentSaveData;
    public GameSettings CurrentSettings => currentSettings;
    public bool HasSaveData => currentSaveData != null;
    public int ManualSlotCount => manualSlotCount;

    public float PlayTimeSeconds => _playTimeAtLoad + (Time.realtimeSinceStartup - _sessionStartRealtime);

    protected override void Awake()
    {
        base.Awake();

        // 다른 씬에 놓인 중복 오브젝트는 곧 파괴된다. 파일을 읽거나 이벤트를 쏘지 않게 여기서 멈춘다.
        if (Instance != this) return;

        if (!Directory.Exists(saveDataFolderPath)) Directory.CreateDirectory(saveDataFolderPath);
        if (!Directory.Exists(settingsFolderPath)) Directory.CreateDirectory(settingsFolderPath);

        LoadSettings();

        // 게임을 켜면 오토세이브부터 읽는다. 메인메뉴에서도 "어디까지 해금됐는지"를 알아야 하기 때문이다.
        // 오토세이브가 없으면(첫 실행) 빈 세이브로 시작한다. DialogueTrigger 로 대화를 바로 띄우는 테스트 씬에서
        // Ink 의 TriggerStoryFlag 가 "세이브 없음" 경고를 내지 않게 하는 역할도 겸한다.
        bool loaded = loadAutoSaveOnBoot && LoadGameData(StoryIds.Slot.AutoSave);
        if (!loaded) CreateNewGame("");
    }

    #region [1] 설정 파일 (System Settings)

    private string SettingsPath => Path.Combine(settingsFolderPath, "settings.json");

    /// <summary>
    /// 설정 값이 바뀌었다. 대화창 배경처럼 설정에 따라 모습이 달라지는 쪽이 구독한다.
    /// (음량과 텍스트 속도는 쓰는 쪽이 매번 CurrentSettings 를 읽으므로 구독하지 않아도 바로 반영된다)
    /// </summary>
    public static event Action SettingsChanged;

    // 바뀌었지만 아직 파일에 쓰지 않은 설정이 있는가.
    private bool _settingsDirty = false;

    /// <summary>
    /// 설정 값을 바꾼 뒤 부른다. 화면/언어에 바로 적용하고 구독자에게 알린다.
    /// 파일에는 쓰지 않는다. 슬라이더를 끄는 동안 매 프레임 불리기 때문이다. 저장은 설정 창이 닫힐 때 SaveSettings 가 한다.
    /// </summary>
    public void NotifySettingsChanged()
    {
        _settingsDirty = true;
        GameSettingsApplier.Apply(currentSettings);
        SettingsChanged?.Invoke();
    }

    public void SaveSettings()
    {
        WriteTextAtomic(SettingsPath, JsonUtility.ToJson(currentSettings, true));
        _settingsDirty = false;
    }

    protected override void OnApplicationQuit()
    {
        // 설정 창을 연 채로 게임을 끄면 닫힐 때의 저장이 일어나지 않는다. 여기서 마저 쓴다.
        if (Instance == this && _settingsDirty) SaveSettings();
        base.OnApplicationQuit();
    }

    public void LoadSettings()
    {
        // 기본값으로 만든 뒤 파일 내용을 덮어쓴다. 구버전 파일에 없는 항목은 기본값으로 남는다.
        currentSettings = new GameSettings();

        if (File.Exists(SettingsPath))
        {
            try
            {
                JsonUtility.FromJsonOverwrite(File.ReadAllText(SettingsPath), currentSettings);
                currentSettings.Sanitize();
            }
            catch (Exception e)
            {
                Debug.LogError($"[DataManager] 설정 파일을 읽지 못해 기본값으로 시작합니다: {SettingsPath}\n{e}");
                currentSettings = new GameSettings();
            }
        }
        else
        {
            SaveSettings();
        }

        GameSettingsApplier.Apply(currentSettings);
        SettingsChanged?.Invoke();
    }

    #endregion

    #region [2] 세이브 파일 입출력

    private string GameSavePath(int slotIndex) =>
        slotIndex == StoryIds.Slot.AutoSave
            ? Path.Combine(saveDataFolderPath, "autosave.json")
            : Path.Combine(saveDataFolderPath, $"save_slot_{slotIndex:D2}.json");

    /// <summary>
    /// 새 게임 데이터를 메모리에 만든다. 파일은 아직 쓰지 않는다.
    /// (프롤로그는 세이브/로드가 해금되기 전이라 첫 파일은 오토세이브로만 생긴다)
    /// </summary>
    public void CreateNewGame(string startingChapterId)
    {
        currentSaveData = GameSaveData.CreateNew(startingChapterId);
        _playTimeAtLoad = 0f;
        _sessionStartRealtime = Time.realtimeSinceStartup;
        UnlocksChanged?.Invoke();
    }

    /// <summary>
    /// 메모리에 있는 세이브를 통째로 바꾼다. (로드 흐름이나 테스트에서 사용)
    /// </summary>
    public void SetCurrentSaveData(GameSaveData data)
    {
        currentSaveData = data;
        currentSaveData?.EnsureNotNull();
        _playTimeAtLoad = data?.meta?.playTimeSeconds ?? 0f;
        _sessionStartRealtime = Time.realtimeSinceStartup;
        UnlocksChanged?.Invoke();
    }

    /// <summary>
    /// 오토세이브. 검은 글씨. 해금 여부와 관계없이 언제든 가능하다 (프롤로그 포함).
    /// StoryDirector 가 StoryStep.autoSaveAfter 항목이 끝날 때 부른다.
    /// </summary>
    public void AutoSave()
    {
        if (!HasSaveData) { Debug.LogWarning("[DataManager] 세이브 데이터가 없어 오토세이브를 건너뜁니다."); return; }
        WriteSave(currentSaveData, StoryIds.Slot.AutoSave, isManual: false);
    }

    /// <summary>
    /// 수동세이브. 보라색 글씨. 자수정 해금 이후에만 가능 (enforceUnlockRules 가 켜져 있을 때).
    /// 성공하면 true.
    /// </summary>
    public bool ManualSave(int slotIndex)
    {
        if (!HasSaveData) { Debug.LogWarning("[DataManager] 세이브 데이터가 없어 저장할 수 없습니다."); return false; }

        if (slotIndex == StoryIds.Slot.AutoSave)
        {
            Debug.LogWarning("[DataManager] 슬롯 0 은 오토세이브 전용입니다. 수동세이브는 1 이상 슬롯을 쓰세요.");
            return false;
        }

        if (enforceUnlockRules && !currentSaveData.ledger.IsUnlocked(StoryIds.Unlock.Amethyst))
        {
            Debug.LogWarning("[DataManager] 자수정이 해금되지 않아 수동세이브를 할 수 없습니다.");
            return false;
        }

        WriteSave(currentSaveData, slotIndex, isManual: true);
        return true;
    }

    /// <summary>
    /// 구버전 호환용. 슬롯 0 이면 오토, 아니면 수동으로 취급한다.
    /// 새 코드는 AutoSave() / ManualSave(slot) 을 쓸 것.
    /// </summary>
    public void SaveGameData(GameSaveData data, int slotIndex)
    {
        WriteSave(data, slotIndex, isManual: slotIndex != StoryIds.Slot.AutoSave);
    }

    private void WriteSave(GameSaveData data, int slotIndex, bool isManual)
    {
        // 저장 직전에 메타를 채운다. 사람이 읽는 라벨은 저장하지 않는다 (SaveMeta 의 NOTE 참고).
        data.meta.savedAtIso = DateTime.Now.ToString("o");
        data.meta.isManual = isManual;
        data.meta.playTimeSeconds = PlayTimeSeconds;

        WriteTextAtomic(GameSavePath(slotIndex), JsonUtility.ToJson(data, true));
        Debug.Log($"[DataManager] 저장 완료 → 슬롯 {slotIndex} ({(isManual ? "수동" : "오토")}): {DescribeCursor(data.cursor)}");
    }

    /// <summary>
    /// 파일을 읽어 현재 세이브로 삼는다. 성공하면 true.
    /// 씬 전환과 재개는 하지 않는다. 그 뒤에 StoryDirector.ResumeFromCurrentSave() 를 부를 것.
    ///
    /// 수동 슬롯을 불러오면 그 내용으로 오토세이브도 덮어쓴다.
    /// 오토세이브는 "지금 이어 가는 진행"이어야 하므로, 다음에 게임을 켰을 때 방금 불러온 진행이 읽히게 하기 위해서다.
    /// </summary>
    public bool LoadGameData(int slotIndex)
    {
        GameSaveData loaded = PeekGameData(slotIndex);
        if (loaded == null) return false;

        SetCurrentSaveData(loaded);
        Debug.Log($"[DataManager] 불러오기 완료 ← 슬롯 {slotIndex}: {DescribeCursor(loaded.cursor)}");

        if (slotIndex != StoryIds.Slot.AutoSave) AutoSave();
        return true;
    }

    /// <summary>디버그 로그용. 플레이어에게 보이는 문장이 아니므로 번역하지 않는다.</summary>
    private static string DescribeCursor(ProgressCursor cursor) =>
        $"{cursor.chapterId} day {cursor.dayIndex} {cursor.timeSlot} / last={cursor.lastCompletedStepId}";

    /// <summary>
    /// 파일을 읽기만 하고 현재 세이브는 건드리지 않는다. 로그 UI 미리보기용. 없으면 null.
    /// </summary>
    public GameSaveData PeekGameData(int slotIndex)
    {
        string path = GameSavePath(slotIndex);
        if (!File.Exists(path)) return null;

        try
        {
            GameSaveData data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
            data?.EnsureNotNull();
            return data;
        }
        catch (Exception e)
        {
            Debug.LogError($"[DataManager] 세이브 파일을 읽지 못했습니다: {path}\n{e}");
            return null;
        }
    }

    /// <summary>
    /// 세이브 로그 UI 용. 슬롯 0(오토) + 수동 슬롯 1~N 의 메타만 모아 돌려준다.
    /// </summary>
    public List<SaveSlotInfo> ListSaveSlots()
    {
        var list = new List<SaveSlotInfo>();
        for (int slot = StoryIds.Slot.AutoSave; slot <= manualSlotCount; slot++)
        {
            GameSaveData data = PeekGameData(slot);
            list.Add(new SaveSlotInfo { slotIndex = slot, meta = data?.meta, cursor = data?.cursor });
        }
        return list;
    }

    public void DeleteGameData(int slotIndex)
    {
        string path = GameSavePath(slotIndex);
        if (File.Exists(path))
        {
            File.Delete(path);
            Debug.Log($"[DataManager] 세이브 삭제: {path}");
        }
    }

    /// <summary>
    /// 임시 파일에 먼저 쓰고 이름을 바꾼다. 쓰는 도중 게임이 죽어도 기존 파일이 반쪽짜리로 남지 않는다.
    /// </summary>
    private static void WriteTextAtomic(string path, string contents)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, contents);
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    #endregion

    #region [3] 세이브 데이터 변경 입구

    // 아래 함수들은 전부 "세이브가 없으면 경고 후 무시"한다.
    // 호출자는 성공 여부를 신경 쓰지 않아도 되고, 로그로 상황을 알 수 있다.

    private bool EnsureSave(string action)
    {
        if (HasSaveData) return true;
        Debug.LogWarning($"[DataManager] 세이브 데이터가 없습니다. {action} 을(를) 무시합니다.");
        return false;
    }

    /// <summary>
    /// 스토리 플래그를 심는다. Ink 의 EXTERNAL TriggerStoryFlag("...") 가 여기로 온다.
    /// 플래그 ID 는 문자열이다. 새 플래그를 만들 때 C# 을 고칠 필요가 없다.
    /// </summary>
    public void TriggerStoryFlag(string flagId)
    {
        if (!EnsureSave($"플래그 {flagId}")) return;
        if (string.IsNullOrWhiteSpace(flagId)) { Debug.LogWarning("[DataManager] 빈 플래그 ID 는 무시합니다."); return; }

        if (currentSaveData.ledger.AddFlag(flagId.Trim()))
            Debug.Log($"[DataManager] 플래그 추가: {flagId}");
    }

    /// <summary>구버전 호환. enum 을 이름 문자열로 바꿔 저장한다 (정수로 저장하지 않는다).</summary>
    public void TriggerStoryFlag(EStoryFlag flag) => TriggerStoryFlag(flag.ToString());

    public bool HasStoryFlag(string flagId) => HasSaveData && currentSaveData.ledger.HasFlag(flagId);

    /// <summary>탐색 파트에서 단서를 획득했을 때.</summary>
    public void AddClue(string clueId)
    {
        if (!EnsureSave($"단서 {clueId}")) return;
        if (!currentSaveData.ledger.clueIds.Contains(clueId))
        {
            currentSaveData.ledger.clueIds.Add(clueId);
            Debug.Log($"[DataManager] 단서 획득: {clueId}");
        }
    }

    /// <summary>창역을 골랐을 때. 수첩 보라색 기록 + 내용 플래그를 한 번에 남긴다.</summary>
    public void AddCreativeRecord(CreativeRecord record)
    {
        if (!EnsureSave("창역 기록")) return;
        if (string.IsNullOrEmpty(record.chapterId)) record.chapterId = currentSaveData.cursor.chapterId;
        currentSaveData.ledger.creativeLog.Add(record);
        if (!string.IsNullOrEmpty(record.flagId)) currentSaveData.ledger.AddFlag(record.flagId);
    }

    /// <summary>공황 포로가 뱉은 말. 엔딩 크레딧 전용.</summary>
    public void AddCreditFlag(string creditFlagId)
    {
        if (!EnsureSave($"크레딧 플래그 {creditFlagId}")) return;
        if (!currentSaveData.ledger.creditFlags.Contains(creditFlagId))
            currentSaveData.ledger.creditFlags.Add(creditFlagId);
    }

    /// <summary>데미안의 통역으로 위기를 모면한 인물. 다음 챕터 정보원 후보.</summary>
    public void MarkCharacterSpared(string characterId)
    {
        if (!EnsureSave($"인물 {characterId}")) return;
        if (!currentSaveData.ledger.sparedCharacters.Contains(characterId))
            currentSaveData.ledger.sparedCharacters.Add(characterId);
    }

    /// <summary>기능 해금. StoryIds.Unlock 상수를 넘긴다.</summary>
    public void Unlock(string unlockId)
    {
        if (!EnsureSave($"해금 {unlockId}")) return;
        if (!currentSaveData.ledger.Unlock(unlockId)) return;   // 빈 ID 이거나 이미 해금됨

        Debug.Log($"[DataManager] 해금: {unlockId}");
        UnlocksChanged?.Invoke();
    }

    public bool IsUnlocked(string unlockId) => HasSaveData && currentSaveData.ledger.IsUnlocked(unlockId);

    /// <summary>
    /// 게임 전체 1회 팝업을 띄워도 되는지. true 면 띄우고, 띄운 것으로 기록된다.
    /// 세이브가 없으면 항상 true (테스트 편의).
    /// </summary>
    public bool TryConsumeOneTimePopup(string popupId)
    {
        if (!HasSaveData) return true;
        return currentSaveData.ledger.TryConsumeOneTimePopup(popupId);
    }

    #endregion
}
