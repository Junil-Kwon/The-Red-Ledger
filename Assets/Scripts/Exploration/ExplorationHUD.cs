using System.Collections;
using TMPro;
using UnityEngine;

// =====================================================================================
//  ExplorationHUD
//
//  탐색 화면 위에 얹히는 UI 세 가지를 관리한다.
//
//  1) 장소 배너 (상단 중앙)
//     장소에 들어왔을 때 장소 이름을 잠깐 보여 주고 서서히 사라진다.
//     씬이 시작될 때 한 번 뜨고, 다시 띄우고 싶으면 ShowLocationBanner() 를 부른다.
//
//  2) 대상 이름 표시줄 (화면 한쪽에 고정)
//     커서가 대상에 초점을 맞추면 그 대상의 이름이 뜬다. 초점이 풀리면 사라진다.
//     이름은 대상의 ExplorationMarker 가 정한다. 마커가 없거나 이름이 비어 있으면 뜨지 않는다.
//     표시줄의 자리는 씬에서 정하고, 폭만 글자 길이에 맞춰 늘어난다.
//     장소 배너와는 서로 영향을 주지 않는다.
//
//  3) 대화창
//     대화가 재생되는 동안에만 보인다.
//     DialogueManager 는 "DialogueTextBox" 태그가 붙은 활성 오브젝트를 찾아 거기에 글자를 찍으므로,
//     대화창을 SetActive 로 끄면 다음 대화가 텍스트박스를 찾지 못한다.
//     그래서 오브젝트는 항상 켜 두고 CanvasGroup 의 투명도로만 숨긴다.
//     (선택지가 들어갈 "PlayerChoices" 오브젝트도 같은 이유로 항상 켜 둔다)
// =====================================================================================
public class ExplorationHUD : MonoBehaviour
{
    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] private ExplorationField _field;

    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] private ExplorationCursor _cursor;

    // ---------------------------------------------------------------------------------
    //  장소 배너
    // ---------------------------------------------------------------------------------
    [Header("장소 배너 (상단 중앙)")]
    [SerializeField] private CanvasGroup _locationBanner;
    [SerializeField] private TextMeshProUGUI _locationText;

    [Tooltip("나타나는 데 걸리는 시간(초)")]
    [SerializeField] private float _bannerFadeInSeconds = 0.3f;

    [Tooltip("다 나타난 뒤 머무는 시간(초)")]
    [SerializeField] private float _bannerHoldSeconds = 2.5f;

    [Tooltip("사라지는 데 걸리는 시간(초)")]
    [SerializeField] private float _bannerFadeOutSeconds = 1f;

    // ---------------------------------------------------------------------------------
    //  대상 이름 표시줄
    // ---------------------------------------------------------------------------------
    [Header("대상 이름 표시줄")]
    [SerializeField] private CanvasGroup _focusBar;
    [SerializeField] private TextMeshProUGUI _focusText;

    [Tooltip("글자 좌우의 여백(픽셀). 표시줄의 폭은 글자 길이 + 이 여백의 두 배가 된다")]
    [SerializeField] private float _focusBarPaddingX = 32f;

    [Tooltip("표시줄의 최소 폭(픽셀). 이름이 짧아도 이보다 좁아지지 않는다")]
    [SerializeField] private float _focusBarMinWidth = 220f;

    // ---------------------------------------------------------------------------------
    //  대화창
    // ---------------------------------------------------------------------------------
    [Header("대화창")]
    [SerializeField] private CanvasGroup _dialoguePanel;

    [Tooltip("대화창을 내릴 때 지울 텍스트. DialogueTextBox 태그가 붙은 그 텍스트를 연결한다")]
    [SerializeField] private TextMeshProUGUI _dialogueText;

    private RectTransform _focusBarRect;
    private Coroutine _bannerRoutine;
    private bool _isDialogueShown = false;

    // =================================================================================
    //  생명주기
    // =================================================================================

    private void Awake()
    {
        if (_field == null) _field = FindAnyObjectByType<ExplorationField>();
        if (_cursor == null) _cursor = FindAnyObjectByType<ExplorationCursor>();

        if (_focusBar != null) _focusBarRect = _focusBar.GetComponent<RectTransform>();
    }

    private void OnEnable()
    {
        if (_cursor != null) _cursor.OnFocusChanged += HandleFocusChanged;
    }

    private void OnDisable()
    {
        if (_cursor != null) _cursor.OnFocusChanged -= HandleFocusChanged;
        _bannerRoutine = null;   // 비활성화되면 코루틴은 엔진이 멈춘다
    }

    private void Start()
    {
        SetDialogueShown(false);
        SetGroupVisible(_locationBanner, false);
        ShowFocusName(_cursor != null ? _cursor.Focused : null);
        ShowLocationBanner();
    }

    private void Update()
    {
        bool isPlaying = _field != null && _field.IsDialoguePlaying;
        if (isPlaying != _isDialogueShown) SetDialogueShown(isPlaying);
    }

    // =================================================================================
    //  장소 배너
    // =================================================================================

    /// <summary>
    /// 장소 이름을 상단 중앙에 띄웠다가 서서히 지운다. 이미 떠 있으면 처음부터 다시 시작한다.
    /// 장소 이름이 비어 있으면 아무것도 띄우지 않는다.
    /// </summary>
    public void ShowLocationBanner()
    {
        if (_locationBanner == null) return;

        if (_bannerRoutine != null)
        {
            StopCoroutine(_bannerRoutine);
            _bannerRoutine = null;
        }

        string locationName = _field != null ? _field.LocationName : "";
        if (string.IsNullOrEmpty(locationName))
        {
            SetGroupVisible(_locationBanner, false);
            return;
        }

        if (_locationText != null) _locationText.text = locationName;
        _bannerRoutine = StartCoroutine(PlayLocationBanner());
    }

    private IEnumerator PlayLocationBanner()
    {
        yield return FadeGroup(_locationBanner, 1f, _bannerFadeInSeconds);
        yield return new WaitForSecondsRealtime(_bannerHoldSeconds);
        yield return FadeGroup(_locationBanner, 0f, _bannerFadeOutSeconds);

        _bannerRoutine = null;
    }

    /// <summary>
    /// 지금 투명도에서 목표 투명도까지 정해진 시간 동안 옮긴다. 게임 시간이 멈춰 있어도 진행된다.
    /// </summary>
    private static IEnumerator FadeGroup(CanvasGroup group, float targetAlpha, float seconds)
    {
        float startAlpha = group.alpha;

        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / seconds);
            yield return null;
        }

        group.alpha = targetAlpha;
    }

    // =================================================================================
    //  대상 이름 표시줄
    // =================================================================================

    private void HandleFocusChanged(ExplorationInteractable target)
    {
        ShowFocusName(target);
    }

    /// <summary>
    /// 초점 대상의 이름을 표시줄에 띄운다. 대상이 없거나, 마커가 없거나, 이름이 비어 있으면 숨긴다.
    /// </summary>
    private void ShowFocusName(ExplorationInteractable target)
    {
        string label = "";
        if (target != null && target.TryGetComponent(out ExplorationMarker marker))
            label = marker.DisplayName;

        if (string.IsNullOrEmpty(label))
        {
            SetGroupVisible(_focusBar, false);
            return;
        }

        if (_focusText != null)
        {
            _focusText.text = label;

            // 표시줄의 폭을 글자 길이에 맞춘다. 자리는 씬에서 정한 pivot 기준으로 그대로다.
            if (_focusBarRect != null)
            {
                float width = _focusText.GetPreferredValues(label).x + _focusBarPaddingX * 2f;
                _focusBarRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(width, _focusBarMinWidth));
            }
        }

        SetGroupVisible(_focusBar, true);
    }

    // =================================================================================
    //  대화창
    // =================================================================================

    private void SetDialogueShown(bool shown)
    {
        _isDialogueShown = shown;

        SetGroupVisible(_dialoguePanel, shown);

        // 내릴 때 글자를 지워 둔다. 남겨 두면 다음 대화가 시작되는 첫 프레임에 지난 대사가 잠깐 보인다.
        if (!shown && _dialogueText != null) _dialogueText.text = "";
    }

    /// <summary>
    /// 투명도로만 보이고 숨긴다. 이 HUD 의 패널들은 마우스 클릭을 받지 않으므로
    /// CanvasGroup 의 Blocks Raycasts 는 씬에서 꺼 둔 그대로 둔다.
    /// </summary>
    private static void SetGroupVisible(CanvasGroup group, bool visible)
    {
        if (group == null) return;
        group.alpha = visible ? 1f : 0f;
    }
}
