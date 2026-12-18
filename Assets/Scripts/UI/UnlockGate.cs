using UnityEngine;

/// <summary>
/// 잠겨 있는 동안 / 풀린 뒤에 이 오브젝트를 어떻게 보일지.
/// </summary>
public enum EUnlockGateMode
{
    /// <summary>해금 전에는 숨긴다. 아직 존재를 알려 주고 싶지 않은 기능.</summary>
    HideWhileLocked,

    /// <summary>해금 전에도 보이지만 흐리게 하고 누를 수 없게 한다. "나중에 열린다"를 미리 보여 주고 싶은 기능.</summary>
    DisableWhileLocked,

    /// <summary>해금되면 숨긴다. HideWhileLocked 와 짝지어 해금 전/후의 모습을 통째로 바꿀 때 쓴다.</summary>
    HideOnceUnlocked,
}

/// <summary>
/// 해금 여부에 따라 UI 한 덩어리를 숨기거나 잠근다. 설정 창의 항목 한 줄, 수첩의 탭, 메뉴 버튼 등에 붙인다.
///
/// 해금 여부는 현재 세이브(Ledger.unlocks)에서 읽는다. 게임을 켜면 오토세이브가 현재 세이브가 되므로 메인메뉴에서도 그대로 동작한다.
/// 해금이 추가되거나 세이브가 바뀌면(불러오기, 새 게임) DataManager.UnlocksChanged 를 받아 스스로 갱신한다.
///
/// 주의: 이 컴포넌트가 붙은 오브젝트는 씬/프리팹에서 켜 둔 채로 둘 것. 꺼 둔 채 저장하면 Awake 가 불리지 않아 끝내 나타나지 않는다.
/// (부모가 꺼져 있는 것은 괜찮다. 부모가 처음 켜질 때 Awake 가 불린다)
///
/// 연출처럼 코드에서 갈라야 하는 것은 이 컴포넌트 대신 DataManager.Instance.IsUnlocked(StoryIds.Unlock.XXX) 로 직접 묻는다.
/// </summary>
public class UnlockGate : MonoBehaviour
{
    [Tooltip("이 기능을 여는 해금. 목록은 StoryIds.Unlock 에 정의한다. (없음)이면 항상 풀린 것으로 본다")]
    [UnlockId] [SerializeField] private string _unlockId;

    [SerializeField] private EUnlockGateMode _mode = EUnlockGateMode.HideWhileLocked;

    [Tooltip("DisableWhileLocked 일 때 잠긴 동안의 투명도")]
    [Range(0f, 1f)] [SerializeField] private float _lockedAlpha = 0.4f;

    private CanvasGroup _canvasGroup;

    public bool IsUnlocked
    {
        get
        {
            if (string.IsNullOrEmpty(_unlockId)) return true;

            DataManager data = DataManager.Instance;   // 게임 종료 중에는 null
            return data != null && data.IsUnlocked(_unlockId);
        }
    }

    // OnEnable/OnDisable 이 아니라 Awake/OnDestroy 에서 구독한다.
    // 스스로를 꺼서 숨긴 뒤에도 해금 소식을 받아 다시 켜져야 하기 때문이다.
    private void Awake()
    {
        DataManager.UnlocksChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        DataManager.UnlocksChanged -= Refresh;
    }

    public void Refresh()
    {
        bool unlocked = IsUnlocked;

        switch (_mode)
        {
            case EUnlockGateMode.HideWhileLocked:
                gameObject.SetActive(unlocked);
                break;

            case EUnlockGateMode.HideOnceUnlocked:
                gameObject.SetActive(!unlocked);
                break;

            case EUnlockGateMode.DisableWhileLocked:
                if (_canvasGroup == null && !TryGetComponent(out _canvasGroup))
                    _canvasGroup = gameObject.AddComponent<CanvasGroup>();
                _canvasGroup.interactable = unlocked;
                _canvasGroup.alpha = unlocked ? 1f : _lockedAlpha;
                break;
        }
    }
}
