using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면의 "전체 UI 숨기기" 버튼. 누르면 UIHideTarget 이 붙은 UI 가 모두 사라지고 그림만 남는다.
/// 되돌리는 방법은 둘이다: 화면 아무 곳이나 누르거나(이 컴포넌트), Esc 를 누른다(PausePopup.OnBackKey).
///
/// 이 버튼 자신도 UIHideTarget(System Canvas) 안에 있어 함께 사라진다. 그래서 숨긴 동안의 클릭은
/// 화면 전체를 덮는 투명한 버튼(_restoreCatcher)이 대신 받는다.
/// _restoreCatcher 는 숨겨지는 캔버스 안에 있어도 눌려야 하므로 CanvasGroup 의 Ignore Parent Groups 를 켜 둔다.
/// 평소에는 꺼 두고 숨긴 동안에만 켠다.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIHideButton : MonoBehaviour
{
    [Tooltip("UI 를 숨긴 동안 화면 전체를 덮어 클릭을 받는 투명한 버튼. CanvasGroup 의 Ignore Parent Groups 가 켜져 있어야 한다")]
    [SerializeField] private Button _restoreCatcher;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Hide);
        _restoreCatcher.onClick.AddListener(Restore);

        UIHideTarget.HiddenChanged += SyncCatcher;
        SyncCatcher();
    }

    private void OnDestroy()
    {
        UIHideTarget.HiddenChanged -= SyncCatcher;

        // 숨긴 채로 씬이 바뀌면 되돌릴 방법이 함께 사라지므로 여기서 되돌린다.
        if (UIHideTarget.IsHidden) UIHideTarget.SetAllHidden(false);
    }

    private void Hide() => UIHideTarget.SetAllHidden(true);
    private void Restore() => UIHideTarget.SetAllHidden(false);

    /// <summary>되돌리기용 투명 버튼은 숨긴 동안에만 켜 둔다. Esc 로 되돌린 경우에도 여기로 온다.</summary>
    private void SyncCatcher()
    {
        if (_restoreCatcher != null) _restoreCatcher.gameObject.SetActive(UIHideTarget.IsHidden);
    }
}
