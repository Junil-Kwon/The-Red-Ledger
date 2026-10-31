/// <summary>
/// 코드에서 직접 써야 하는 문자열 ID 모음.
///
/// 플래그, 단서, 이벤트 ID 는 에셋(StoryChapter, DialogueData)이나 Ink 파일에 적고
/// 코드는 그 값을 읽기만 하므로 여기 두지 않는다.
/// 반면 해금 항목과 일회성 팝업처럼 "코드가 분기하는 키"는 오타를 막기 위해 상수로 모은다.
/// (SceneNames.cs 와 같은 방식)
/// </summary>
public static class StoryIds
{
    /// <summary>Ledger.unlocks 에 들어가는 해금 키.</summary>
    public static class Unlock
    {
        /// <summary>세이브/로드. 프롤로그 종료(씬011, 검은 잉크 일기)에서 해금</summary>
        public const string SaveLoad = "SAVE_LOAD";

        /// <summary>자수정. 챕터1 2일차 오전에 해금. 수동세이브와 창역 기록 열람의 전제</summary>
        public const string Amethyst = "AMETHYST";

        /// <summary>수첩 단서 탭</summary>
        public const string ClueTab = "CLUE_TAB";

        /// <summary>수첩 기록 탭</summary>
        public const string RecordTab = "RECORD_TAB";
    }

    // NOTE: 일회성 시스템 팝업의 키는 여기 두지 않는다.
    //       팝업의 정체는 TutorialPopupManager 의 ETutorialPopupType 하나로만 정의하고,
    //       세이브(Ledger.oneTimePopupsShown)에는 그 enum 의 이름 문자열을 적는다.
    //       같은 팝업을 두 이름으로 부르면 하나를 추가할 때 두 곳을 고쳐야 하고 대응 관계를 사람이 기억해야 한다.

    /// <summary>세이브 파일 슬롯 규칙.</summary>
    public static class Slot
    {
        /// <summary>오토세이브 전용 슬롯. 항상 덮어쓴다. 로그에는 검은 글씨</summary>
        public const int AutoSave = 0;

        /// <summary>수동세이브가 쓸 수 있는 첫 슬롯 번호 (1 부터)</summary>
        public const int FirstManual = 1;
    }
}
