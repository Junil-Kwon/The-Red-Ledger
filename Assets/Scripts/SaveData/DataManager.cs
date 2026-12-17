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
// =====================================================================================

[Serializable]
public class GameSettings
{
    [SerializeField] private float _masterVolume = 1.0f;
    [SerializeField] private float _bgmVolume = 1.0f;
    [SerializeField] private float _sfxVolume = 1.0f;

    public float MasterVolume => _masterVolume;
    public float BgmVolume => _bgmVolume;
    public float SfxVolume => _sfxVolume;

    public void SetMasterVolume(float volume) => _masterVolume = Mathf.Clamp01(volume);
    public void SetBgmVolume(float volume) => _bgmVolume = Mathf.Clamp01(volume);
    public void SetSfxVolume(float volume) => _sfxVolume = Mathf.Clamp01(volume);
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

        if (!Directory.Exists(saveDataFolderPath)) Directory.CreateDirectory(saveDataFolderPath);
        if (!Directory.Exists(settingsFolderPath)) Directory.CreateDirectory(settingsFolderPath);

        LoadSettings();

        // NOTE: 정식 흐름에서는 StoryDirector.StartNewGame() / 세이브 로드가 세이브 데이터를 만든다.
        //       지금은 DialogueTrigger 로 대화를 바로 띄우는 테스트 씬이 있어서,
        //       Ink 의 TriggerStoryFlag 가 "세이브 없음" 경고를 내지 않도록 임시로 빈 세이브를 만들어 둔다.
        //       메인메뉴 → 새 게임 / 불러오기 흐름이 붙으면 이 줄은 지워도 된다.
        if (currentSaveData == null) CreateNewGame("");
    }

    #region [1] 설정 파일 (System Settings)

    private string SettingsPath => Path.Combine(settingsFolderPath, "settings.json");

    public void SaveSettings()
    {
        WriteTextAtomic(SettingsPath, JsonUtility.ToJson(currentSettings, true));
    }

    public void LoadSettings()
    {
        if (!File.Exists(SettingsPath))
        {
            currentSettings = new GameSettings();
            SaveSettings();
            return;
        }
        currentSettings = JsonUtility.FromJson<GameSettings>(File.ReadAllText(SettingsPath));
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
    /// </summary>
    public bool LoadGameData(int slotIndex)
    {
        GameSaveData loaded = PeekGameData(slotIndex);
        if (loaded == null) return false;

        SetCurrentSaveData(loaded);
        Debug.Log($"[DataManager] 불러오기 완료 ← 슬롯 {slotIndex}: {DescribeCursor(loaded.cursor)}");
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
        currentSaveData.ledger.Unlock(unlockId);
        Debug.Log($"[DataManager] 해금: {unlockId}");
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
