using UnityEngine;
using TMPro;

/// <summary>
/// 세이브 로그 한 줄. 슬롯 하나를 그린다.
///
/// 색 규칙 (SystemDesign 15. 세이브 시스템)
///   오토세이브 = 검은 글씨 (잉크로 쓴 기록)
///   수동세이브 = 보라색 글씨 (자수정으로만 보이는 압흔)
///
/// 글자는 전부 SaveLabelFormatter 가 현재 언어로 만들어 준다. 여기서는 색과 배치만 다룬다.
/// </summary>
[System.Serializable]
public class GameDataSlot
{
    // 필드 이름은 기존 프리팹 연결을 유지하기 위해 그대로 둔다.
    [Tooltip("라벨: '챕터 1 · 3일차 · 오후'")]
    [SerializeField] private TextMeshProUGUI _chapterText;
    [Tooltip("저장 시각")]
    [SerializeField] private TextMeshProUGUI _ddayText;

    private static readonly Color AutoSaveColor = Color.black;
    private static readonly Color ManualSaveColor = new Color(0.45f, 0.1f, 0.6f); // 보라

    public void SetData(SaveSlotInfo info, StoryDatabase database)
    {
        if (info.IsEmpty)
        {
            _chapterText.text = SaveLabelFormatter.EmptySlot();
            _ddayText.text = "";
            _chapterText.color = AutoSaveColor;
            _ddayText.color = AutoSaveColor;
            return;
        }

        Color color = info.meta.isManual ? ManualSaveColor : AutoSaveColor;
        _chapterText.text = SaveLabelFormatter.Format(info.cursor, database);
        _ddayText.text = info.meta.SavedAt.ToString("yyyy.MM.dd HH:mm");
        _chapterText.color = color;
        _ddayText.color = color;
    }
}

/// <summary>
/// 세이브 / 로드 팝업.
///
/// 슬롯 인덱스는 DataManager 의 파일 슬롯과 1:1 이다.
///   _gameDataSlots[0] = 슬롯 0 = 오토세이브 (저장 모드에서는 클릭해도 저장되지 않는다)
///   _gameDataSlots[1..] = 수동세이브 슬롯
/// </summary>
public class GameDataPopup : MonoBehaviour
{
    [ReadOnly] private bool _isLoad = true; // true = 불러오기 모드, false = 저장 모드
    [SerializeField] private GameDataSlot[] _gameDataSlots;

    [Tooltip("챕터 이름을 번역해 보여 주기 위해 chapterId 를 StoryChapter 로 되찾는 데 쓴다. 비워 두면 StoryDirector 의 것을 빌린다")]
    [SerializeField] private StoryDatabase _database;

    private StoryDatabase Database
    {
        get
        {
            if (_database != null) return _database;
            // Singleton.Instance 는 없으면 빈 오브젝트를 만들어 버리므로, 있는지만 조용히 찾는다.
            StoryDirector director = FindAnyObjectByType<StoryDirector>();
            return director != null ? director.Database : null;
        }
    }

    public void OpenPopup(bool isLoad)
    {
        _isLoad = isLoad;
        gameObject.SetActive(true);
        RefreshSlots();
    }

    public void ClosePopup()
    {
        gameObject.SetActive(false);
    }

    /// <summary>
    /// 슬롯 버튼이 호출한다. 인덱스 = 파일 슬롯 번호.
    /// </summary>
    public void OnSlotClicked(int slotIndex)
    {
        if (_isLoad)
        {
            // 불러오기: 파일을 메모리에 올린 뒤 StoryDirector 에게 재개를 맡긴다.
            // 어느 씬을 띄울지는 StoryStep.sceneName 이 정하므로 여기서 씬을 고르지 않는다.
            if (DataManager.Instance.LoadGameData(slotIndex))
            {
                ClosePopup();
                StoryDirector.Instance.ResumeFromCurrentSave();
                return;
            }

            // 빈 슬롯을 눌렀다 = 새 게임. (메인메뉴에 별도의 새 게임 버튼이 생기면 그쪽으로 옮긴다)
            // 프롤로그는 세이브/로드가 해금되기 전이라 첫 파일은 오토세이브로만 생긴다.
            Debug.Log($"[GameDataPopup] 슬롯 {slotIndex} 이(가) 비어 있어 새 게임을 시작합니다.");
            ClosePopup();
            StoryDirector.Instance.StartNewGame();
        }
        else
        {
            // 저장: 수동세이브. 슬롯 0 이거나 자수정 미해금이면 DataManager 가 거부하고 경고를 남긴다.
            if (DataManager.Instance.ManualSave(slotIndex))
                RefreshSlots();
        }
    }

    private void RefreshSlots()
    {
        var infos = DataManager.Instance.ListSaveSlots();
        StoryDatabase database = Database;

        for (int i = 0; i < _gameDataSlots.Length; i++)
        {
            SaveSlotInfo info = i < infos.Count ? infos[i] : new SaveSlotInfo { slotIndex = i, meta = null, cursor = null };
            _gameDataSlots[i].SetData(info, database);
        }
    }
}
