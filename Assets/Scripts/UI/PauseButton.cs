using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 화면의 일시정지 버튼. 누르면 일시정지 창(PausePopup)이 뜬다.
/// 일시정지 창은 씬에 없는 프리팹이라 버튼의 OnClick 에 직접 연결할 대상이 없으므로 이 컴포넌트가 다리 역할을 한다.
///
/// 이 버튼이 화면에 있다는 것이 곧 "지금은 일시정지할 수 있는 화면(심문, 탐색)"이라는 표시이기도 하다.
/// Esc 키도 이 버튼이 있는 화면에서만 일시정지 창을 연다. (PausePopup 참고. 메인메뉴에는 이 버튼이 없다)
/// </summary>
[RequireComponent(typeof(Button))]
public class PauseButton : MonoBehaviour
{
    private static int _activeCount;

    /// <summary>지금 화면에 일시정지 버튼이 있는가.</summary>
    public static bool IsAvailable => _activeCount > 0;

    // 에디터에서 도메인 리로드를 끄고 플레이해도 지난 플레이의 개수가 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _activeCount = 0;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(PausePopup.Open);
    }

    private void OnEnable() => _activeCount++;
    private void OnDisable() => _activeCount--;
}
