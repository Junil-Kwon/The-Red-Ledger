using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

/// <summary>
/// 메인메뉴. 버튼 구성은 이어하기(또는 새 게임) / 불러오기 / 설정 / 게임 종료.
///   첫 버튼   : 이어 갈 오토세이브가 있으면 "이어하기", 없으면 "새 게임"으로 글자와 동작이 함께 바뀐다
///   불러오기 : 세이브 로그(GameDataPopup)를 불러오기 모드로 연다. 버튼 OnClick 에서 GameDataPopup.OpenPopup(true) 로 직접 연결
///   설정     : 설정 창(SettingsPopup 프리팹). 인게임과 같은 창이다
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    // 첫 버튼의 글자. Localization 테이블 UI 의 키.
    private const string UiTable = "UI";
    private const string ContinueKey = "MainMenu.Continue";
    private const string NewGameKey = "MainMenu.NewGame";

    [SerializeField] private Image _backgroundImage;

    [Tooltip("첫 버튼(이어하기 / 새 게임)의 글자. 상태에 따라 가리키는 테이블 항목을 바꾼다")]
    [SerializeField] private LocalizeStringEvent _continueLabel;

    // 이어 갈 오토세이브가 있는가. 들어올 때 한 번 정한다.
    private bool _canContinue;

    /// <summary>
    /// 첫 버튼. OnClick 에 연결한다. 이어 갈 진행이 있으면 이어하기, 없으면 새 게임.
    /// </summary>
    public void ContinueOrStartNewGame()
    {
        if (_canContinue) ContinueGame();
        else StartNewGame();
    }

    /// <summary>
    /// 이어하기. 오토세이브를 읽어 마지막으로 끝낸 항목 다음부터 재개한다.
    /// </summary>
    public void ContinueGame()
    {
        StoryDirector.Instance.ContinueFromAutoSave();
    }

    /// <summary>
    /// 새 게임.
    /// 세이브를 새로 만들고 StoryDatabase.startingChapter(프롤로그)의 첫 항목부터 재생한다.
    /// 어느 씬을 띄울지는 그 항목의 sceneName 이 정하므로 여기서 씬을 고르지 않는다.
    /// </summary>
    public void StartNewGame()
    {
        StoryDirector.Instance.StartNewGame();
    }

    /// <summary>설정 창을 연다. 버튼 OnClick 에 연결한다.</summary>
    public void OpenSettings()
    {
        SettingsPopup.Open();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public void QuitGame()
    {
    #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // 에디터 플레이 모드 종료
    #else
        Application.Quit(); // 빌드된 게임 종료
    #endif
    }

    void Awake()
    {
        // 게임 시작 시 게임 클리어 여부에 따른 배경 이미지 설정
        // ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
    }

    void Start()
    {
        // 메인메뉴에 머무는 동안에는 오토세이브 파일이 바뀌지 않으므로 들어올 때 한 번만 본다.
        // (Awake 가 아니라 Start 인 이유: DataManager / StoryDirector 의 Awake 가 끝난 뒤여야 한다)
        _canContinue = StoryDirector.Instance.CanContinueFromAutoSave();

        // 글자는 테이블 항목만 바꿔 준다. 실제 문장은 LocalizeStringEvent 가 현재 언어로 넣고, 언어를 바꾸면 다시 넣는다.
        if (_continueLabel != null)
            _continueLabel.StringReference.SetReference(UiTable, _canContinue ? ContinueKey : NewGameKey);
    }
}
