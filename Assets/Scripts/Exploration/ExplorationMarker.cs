using UnityEngine;
using UnityEngine.Localization;

// =====================================================================================
//  ExplorationMarker
//
//  상호작용 대상의 "보이는 부분". ExplorationInteractable 과 같은 오브젝트에 붙인다.
//
//  ExplorationInteractable 은 대화, 조건, 세이브 기록만 다루고 화면 표시는 모른다.
//  이 컴포넌트가 그 빈자리를 맡는다.
//    - 이름   : 커서가 초점을 맞췄을 때 HUD 의 이름 표시줄에 뜨는 글자.
//    - 아이콘 : 대상 한가운데에 얹는 둥근 표식. 평소에는 반투명하게 가만히 있고,
//               커서가 다가와 말을 걸 수 있게 되면(초점이 맞으면) 점멸한다.
//               지금 말을 걸 수 없는 대상(등장 조건 미달, 1회성 완료)은 아이콘이 숨는다.
//
//  아이콘은 자식 오브젝트의 SpriteRenderer 하나를 연결한다. 비워 두면 이름만 쓴다.
//  마커가 없어도 상호작용 자체는 된다 (그 경우 이름 표시줄이 뜨지 않는다).
// =====================================================================================
[RequireComponent(typeof(ExplorationInteractable))]
public class ExplorationMarker : MonoBehaviour
{
    // ---------------------------------------------------------------------------------
    //  이름
    // ---------------------------------------------------------------------------------
    [Header("이름")]
    [Tooltip("에디터 메모 겸 임시 표시용 이름. localizedName 이 비어 있을 때만 화면에 나온다")]
    [SerializeField] private string _nameMemo;

    [Tooltip("플레이어에게 보이는 이름. Localization 테이블 항목을 연결한다")]
    [SerializeField] private LocalizedString _localizedName;

    // ---------------------------------------------------------------------------------
    //  아이콘
    // ---------------------------------------------------------------------------------
    [Header("아이콘")]
    [Tooltip("대상 한가운데에 얹을 표식. 비워 두면 아이콘 없이 이름만 쓴다")]
    [SerializeField] private SpriteRenderer _icon;

    [Tooltip("평소 색. 투명도를 낮춰 대상 위에 은은하게 얹는다")]
    [SerializeField] private Color _idleColor = new Color(1f, 1f, 1f, 0.35f);

    [Tooltip("초점이 맞은 동안 평소 색과 이 색 사이를 오가며 점멸한다")]
    [SerializeField] private Color _blinkColor = Color.white;

    [Tooltip("점멸 속도 (초당 회)")]
    [SerializeField] private float _blinkSpeed = 1.5f;

    private ExplorationInteractable _interactable;
    private bool _isFocused = false;
    private float _focusedAt = 0f;

    /// <summary>플레이어에게 보이는 이름. 테이블이 연결되지 않았으면 메모를 대신 보여 준다.</summary>
    public string DisplayName
    {
        get
        {
            if (_localizedName != null && !_localizedName.IsEmpty)
                return _localizedName.GetLocalizedString();
            return _nameMemo ?? "";
        }
    }

    private void Awake()
    {
        _interactable = GetComponent<ExplorationInteractable>();
        if (_icon != null) _icon.color = _idleColor;
    }

    private void Update()
    {
        if (!_isFocused || _icon == null) return;

        // 초점이 맞은 순간 가장 밝게 시작해서 평소 색과 밝은 색 사이를 오간다.
        float phase = (Time.unscaledTime - _focusedAt) * _blinkSpeed * Mathf.PI * 2f;
        float blink = 0.5f + 0.5f * Mathf.Cos(phase);
        _icon.color = Color.Lerp(_idleColor, _blinkColor, blink);
    }

    /// <summary>커서의 초점이 이 대상에 맞거나 벗어났을 때 ExplorationCursor 가 부른다.</summary>
    public void SetFocused(bool focused)
    {
        _isFocused = focused;
        _focusedAt = Time.unscaledTime;

        if (_icon != null) _icon.color = focused ? _blinkColor : _idleColor;
    }

    /// <summary>
    /// 말을 걸 수 있는지에 따라 아이콘을 켜고 끈다. 조건이 바뀔 만한 때에 ExplorationField 가 불러 준다.
    /// </summary>
    public void Refresh()
    {
        if (_icon == null || _interactable == null) return;
        _icon.enabled = _interactable.IsAvailable;
    }
}
