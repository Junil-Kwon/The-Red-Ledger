using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 일시정지 창. 인게임(심문, 탐색)에서 일시정지 버튼(PauseButton)이나 Esc 로 연다.
/// 버튼 구성은 계속하기 / 설정 / 메인화면으로.
///
/// 설정 창(SettingsPopup)과 같은 방식으로 산다: 씬에 놓지 않고, 처음 열 때 프리팹을 한 번 만들어 씬이 바뀌어도 유지한다.
///
/// 떠 있는 동안 게임 입력을 막는다 (설정 창과 같다)
///   - 키보드/게임 클릭 : InputManager.SetPaused 로 Dialogue / Exploration 액션 맵을 끈다
///   - UI 클릭          : 화면 전체를 덮는 Backdrop 이 창 바깥의 클릭을 받아 삼킨다
///   Time.timeScale 은 건드리지 않는다. 입력만 멈추고 진행 중이던 연출(글자 출력, 페이드)은 끝까지 간다.
///
/// 설정으로 넘어갈 때는 이 창이 꺼지고 설정 창이 뜬다. 설정 창이 닫히면 이 창이 다시 뜬다.
/// 두 창이 각자 켜질 때 일시정지를 걸고 꺼질 때 풀기 때문에, 넘어가는 사이에도 게임 입력이 새지 않는다
/// (한 창이 꺼지고 다른 창이 켜지는 일이 같은 프레임 안에서 끝난다).
///
/// Esc(Common/Back) 는 "한 단계 뒤로"다 (OnBackKey). 일시정지 전용 키가 아니라서 액션 이름도 Pause 가 아니라 Back 이다.
///   UI 를 숨긴 상태면      → UI 를 되돌린다
///   설정 창이 떠 있으면    → 설정 창을 닫는다 (일시정지 창에서 연 것이면 일시정지 창으로 돌아온다)
///   일시정지 창이 떠 있으면 → 닫고 게임으로 돌아간다
///   아무것도 없으면        → 일시정지 창을 연다. 단 일시정지 버튼이 있는 화면에서만
/// </summary>
public class PausePopup : MonoBehaviour
{
    // Addressables 주소. 프리팹을 옮기거나 이름을 바꾸면 여기와 Addressables Groups 창의 주소를 함께 고칠 것.
    private const string PrefabAddress = "Assets/Prefabs/PausePopup.prefab";

    [SerializeField] private Button _resumeButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _mainMenuButton;

    private static PausePopup _instance;

    /// <summary>일시정지 창이 떠 있는가. 창을 만든 적이 없으면 새로 만들지 않고 false.</summary>
    public static bool IsOpen => _instance != null && _instance.gameObject.activeSelf;

    /// <summary>일시정지 창을 연다. 일시정지 버튼과 Esc 가 모두 이것을 부른다.</summary>
    public static void Open()
    {
        if (_instance == null)
        {
            GameObject popup = Addressables.InstantiateAsync(PrefabAddress).WaitForCompletion();
            if (popup == null)
            {
                Debug.LogError($"[PausePopup] 프리팹을 불러오지 못했습니다: {PrefabAddress}");
                return;
            }

            _instance = popup.GetComponent<PausePopup>();
            DontDestroyOnLoad(popup);
        }

        _instance.gameObject.SetActive(true);   // OnEnable 에서 일시정지
    }

    /// <summary>일시정지 창이 떠 있으면 닫고 게임으로 돌아간다.</summary>
    public static void Close()
    {
        if (IsOpen) _instance.gameObject.SetActive(false);   // OnDisable 에서 일시정지 해제
    }

    // =================================================================================
    //  Esc
    // =================================================================================

    // Common 액션 맵은 일시정지 중에도 켜져 있으므로 창이 떠 있을 때의 Esc 도 여기로 온다. (로딩 중에는 꺼져 있다)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ListenForBackKey()
    {
        PlayActions input = InputManager.Input;
        if (input == null) return;

        input.Common.Back.performed -= OnBackKey;
        input.Common.Back.performed += OnBackKey;
    }

    private static void OnBackKey(InputAction.CallbackContext context)
    {
        if (UIHideTarget.IsHidden)
        {
            UIHideTarget.SetAllHidden(false);
            return;
        }

        if (SettingsPopup.IsOpen)
        {
            SettingsPopup.HandleCancelKey();
            return;
        }

        if (IsOpen)
        {
            Close();
            return;
        }

        if (PauseButton.IsAvailable) Open();
    }

    // =================================================================================
    //  버튼
    // =================================================================================

    private void Awake()
    {
        _resumeButton.onClick.AddListener(Close);
        _settingsButton.onClick.AddListener(OpenSettings);
        _mainMenuButton.onClick.AddListener(ReturnToMainMenu);
    }

    private void OnEnable()
    {
        InputManager.SetPaused(true);
    }

    private void OnDisable()
    {
        InputManager.SetPaused(false);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <summary>이 창을 치우고 설정 창을 연다. 설정 창이 닫히면 이 창을 다시 연다.</summary>
    private void OpenSettings()
    {
        gameObject.SetActive(false);
        SettingsPopup.Open(onClosed: Open);
    }

    /// <summary>하던 항목을 버리고 메인메뉴로 돌아간다. 무엇을 정리하는지는 StoryDirector.ReturnToMainMenu 참고.</summary>
    private void ReturnToMainMenu()
    {
        gameObject.SetActive(false);
        StoryDirector.Instance.ReturnToMainMenu();
    }
}
