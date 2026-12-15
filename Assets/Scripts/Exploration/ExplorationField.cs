using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

// =====================================================================================
//  ExplorationField
//
//  탐색 씬 하나(= 장소 하나)의 관리자. 맵 씬에 딱 하나 놓는다.
//
//  탐색 파트를 이루는 것들
//    - ExplorationField        : 이 파일. 장소 이름, 이동 가능 범위, 입력 잠금, 상호작용 오브젝트 갱신.
//    - ExplorationCursor       : 플레이어 아이콘. WASD 로 움직이고, 가까운 대상에 초점을 맞추고, E 로 말을 건다.
//    - ExplorationInteractable : 말을 걸 수 있는 대상 하나 (기존 스크립트). 대화, 조건, 시간대 소모를 담당한다.
//    - ExplorationMarker       : 대상의 "보이는 부분". 이름과 한가운데의 둥근 아이콘, 초점이 맞으면 점멸.
//    - ExplorationHUD          : 장소 배너, 대상 이름 표시줄, 대화창.
//    - ExplorationCamera       : 커서를 따라가는 카메라.
//
//  입력 잠금
//    커서는 매 프레임 IsInputLocked 를 보고, true 면 이동과 상호작용을 멈춘다.
//    이 파일은 같은 값을 InputManager 에 알려, 잠긴 동안 Exploration 액션 맵이 꺼지게 한다.
//      1) 대화 재생 중 (DialogueManager.IsDialoguePlaying) — 자동으로 잠긴다.
//      2) 튜토리얼 팝업이 떠 있는 동안 (TutorialPopupManager.IsPopupOpen) — 자동으로 잠긴다.
//      3) PushLock() 이 불린 동안 — 설정창, 미니게임처럼 대화가 아닌 것이 화면을 차지할 때 직접 건다.
//         PushLock 과 PopLock 은 반드시 짝을 맞춘다.
//
//  상호작용 오브젝트 갱신
//    단서나 플래그가 생기면 다른 오브젝트의 등장 조건이 바뀔 수 있다. 그래서
//      - 씬이 시작될 때
//      - 대화가 하나 끝날 때마다
//      - StoryDirector 가 자유 탐색 항목을 새로 시작할 때 (시간대가 바뀐 직후)
//    씬 안의 모든 ExplorationInteractable 에 RefreshVisibility() 를, 마커에 Refresh() 를 불러 준다.
// =====================================================================================
public class ExplorationField : MonoBehaviour
{
    // ---------------------------------------------------------------------------------
    //  장소
    // ---------------------------------------------------------------------------------
    [Header("장소")]
    [Tooltip("에디터 메모 겸 임시 표시용 이름. localizedLocationName 이 비어 있을 때만 화면에 나온다")]
    [SerializeField] private string _locationMemo;

    [Tooltip("플레이어에게 보이는 장소 이름. Localization 테이블 항목을 연결한다")]
    [SerializeField] private LocalizedString _localizedLocationName;

    // ---------------------------------------------------------------------------------
    //  이동 가능 범위
    // ---------------------------------------------------------------------------------
    [Header("이동 가능 범위 (월드 좌표)")]
    [Tooltip("범위의 중심")]
    [SerializeField] private Vector2 _boundsCenter = Vector2.zero;

    [Tooltip("범위의 가로 세로 크기. 커서는 이 밖으로 나가지 못하고, 카메라도 이 밖을 비추지 않는다")]
    [SerializeField] private Vector2 _boundsSize = new Vector2(24f, 14f);

    private readonly List<ExplorationInteractable> _interactables = new List<ExplorationInteractable>();
    private readonly List<ExplorationMarker> _markers = new List<ExplorationMarker>();

    private DialogueManager _dialogue;
    private StoryDirector _director;
    private int _lockCount = 0;
    private bool _wasDialoguePlaying = false;

    // =================================================================================
    //  조회
    // =================================================================================

    /// <summary>이동 가능 범위.</summary>
    public Rect Bounds => new Rect(_boundsCenter - _boundsSize * 0.5f, _boundsSize);

    /// <summary>플레이어에게 보이는 장소 이름. 테이블이 연결되지 않았으면 메모를 대신 보여 준다.</summary>
    public string LocationName
    {
        get
        {
            if (_localizedLocationName != null && !_localizedLocationName.IsEmpty)
                return _localizedLocationName.GetLocalizedString();
            return _locationMemo ?? "";
        }
    }

    /// <summary>대화가 재생 중인가.</summary>
    public bool IsDialoguePlaying => _dialogue != null && _dialogue.IsDialoguePlaying;

    /// <summary>지금 커서를 움직이거나 말을 걸 수 없는 상태인가.</summary>
    public bool IsInputLocked => _lockCount > 0 || IsDialoguePlaying || TutorialPopupManager.IsPopupOpen;

    /// <summary>씬 안의 모든 상호작용 오브젝트 (꺼져 있는 것 포함).</summary>
    public IReadOnlyList<ExplorationInteractable> Interactables => _interactables;

    // =================================================================================
    //  입력 잠금
    // =================================================================================

    /// <summary>커서 입력을 잠근다. 끝나면 반드시 PopLock() 을 부를 것.</summary>
    public void PushLock() => _lockCount++;

    /// <summary>PushLock() 으로 건 잠금을 하나 푼다.</summary>
    public void PopLock() => _lockCount = Mathf.Max(0, _lockCount - 1);

    // =================================================================================
    //  범위
    // =================================================================================

    /// <summary>
    /// 좌표를 이동 가능 범위 안으로 끌어들인다. padding 만큼 안쪽으로 여유를 둔다 (커서 반지름 등).
    /// </summary>
    public Vector2 ClampToBounds(Vector2 position, float padding = 0f)
    {
        Rect bounds = Bounds;
        float halfWidth = Mathf.Max(0f, bounds.width * 0.5f - padding);
        float halfHeight = Mathf.Max(0f, bounds.height * 0.5f - padding);
        Vector2 center = bounds.center;

        position.x = Mathf.Clamp(position.x, center.x - halfWidth, center.x + halfWidth);
        position.y = Mathf.Clamp(position.y, center.y - halfHeight, center.y + halfHeight);
        return position;
    }

    // =================================================================================
    //  상호작용 오브젝트
    // =================================================================================

    /// <summary>
    /// 씬 안의 상호작용 오브젝트 목록을 다시 모은다. 실행 중에 오브젝트를 새로 만들었다면 불러 준다.
    /// hideWhenUnavailable 로 꺼진 오브젝트도 다시 켜야 하므로 비활성 오브젝트까지 훑는다.
    /// </summary>
    public void CollectInteractables()
    {
        _interactables.Clear();
        _markers.Clear();

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            _interactables.AddRange(root.GetComponentsInChildren<ExplorationInteractable>(includeInactive: true));

        foreach (ExplorationInteractable interactable in _interactables)
        {
            if (interactable.TryGetComponent(out ExplorationMarker marker))
                _markers.Add(marker);
        }
    }

    /// <summary>
    /// 모든 상호작용 오브젝트의 등장 여부와 마커 표시를 현재 세이브 상태에 맞춘다.
    /// </summary>
    public void RefreshInteractables()
    {
        foreach (ExplorationInteractable interactable in _interactables)
        {
            if (interactable != null) interactable.RefreshVisibility();
        }

        foreach (ExplorationMarker marker in _markers)
        {
            if (marker != null) marker.Refresh();
        }
    }

    // =================================================================================
    //  생명주기
    // =================================================================================

    private void Awake()
    {
        CollectInteractables();
    }

    private void OnEnable()
    {
        // Singleton.Instance 는 없으면 빈 오브젝트를 만들어 버리므로, 있는지만 조용히 찾는다.
        _director = FindAnyObjectByType<StoryDirector>();
        if (_director != null) _director.OnExplorationStarted += HandleExplorationStarted;
    }

    private void OnDisable()
    {
        if (_director != null) _director.OnExplorationStarted -= HandleExplorationStarted;
        _director = null;

        InputManager.SetExplorationActive(false);
    }

    private void Start()
    {
        // 탐색 씬은 어차피 대화를 재생하므로 DialogueManager 는 없으면 만들어 둔다.
        _dialogue = DialogueManager.Instance;
        RefreshInteractables();
    }

    private void Update()
    {
        // 대화가 막 끝난 프레임에 한 번 갱신한다. (그 대화가 준 단서/플래그로 다른 오브젝트의 조건이 바뀔 수 있다)
        bool isPlaying = IsDialoguePlaying;
        if (_wasDialoguePlaying && !isPlaying) RefreshInteractables();
        _wasDialoguePlaying = isPlaying;

        InputManager.SetExplorationActive(!IsInputLocked);
    }

    private void HandleExplorationStarted(StoryStep step)
    {
        RefreshInteractables();
    }

    // =================================================================================
    //  에디터 표시
    // =================================================================================

    private void OnDrawGizmos()
    {
        Rect bounds = Bounds;
        Gizmos.color = new Color(1f, 0.4f, 0.7f, 1f);
        Gizmos.DrawWireCube(bounds.center, bounds.size);
    }
}
