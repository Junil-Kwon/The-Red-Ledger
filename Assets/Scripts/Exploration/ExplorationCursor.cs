using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================================
//  ExplorationCursor
//
//  탐색 파트의 플레이어. 주인공은 화면에 캐릭터로 나오지 않고, 이 아이콘이 주인공의 시선을 대신한다.
//
//  하는 일
//    1) 이동     : InputManager 의 Exploration/Move (WASD, 방향키) 를 읽어 Rigidbody2D 로 움직인다.
//                  ExplorationField 의 범위 밖으로 나가지 못하고, 일반 Collider2D(벽, 가구) 에 막힌다.
//    2) 초점     : 반경 안에서 가장 가까운 "지금 말을 걸 수 있는" ExplorationInteractable 하나를 고른다.
//                  대상이 바뀌면 마커를 강조하고 OnFocusChanged 로 알린다 (HUD 가 이름 표시줄을 띄운다).
//    3) 상호작용 : Exploration/Interact (E) 가 눌리면 초점 대상의 TryInteract() 를 부른다.
//
//  대상 쪽 준비물
//    ExplorationInteractable 이 붙은 오브젝트(또는 그 자식)에 Collider2D 가 하나 있어야 감지된다.
//      - Is Trigger 를 켜면 커서가 그 위를 지나다닐 수 있다 (바닥의 관찰 포인트, 서 있는 NPC).
//      - 끄면 커서가 부딪혀 멈춘다 (책상, 침대 같은 가구).
//    어느 쪽이든 커서와의 거리는 Collider 의 가장 가까운 지점까지로 잰다.
//
//  잠금
//    ExplorationField.IsInputLocked 가 true 인 동안(대화 중 등)은 멈춰 서고 초점을 푼다.
// =====================================================================================
[RequireComponent(typeof(Rigidbody2D))]
public class ExplorationCursor : MonoBehaviour
{
    [Tooltip("이 커서가 돌아다니는 탐색 필드. 비워 두면 씬에서 찾는다")]
    [SerializeField] private ExplorationField _field;

    // ---------------------------------------------------------------------------------
    //  이동
    // ---------------------------------------------------------------------------------
    [Header("이동")]
    [Tooltip("초당 이동 거리 (월드 단위)")]
    [SerializeField] private float _moveSpeed = 6f;

    [Tooltip("축별 속도 배율. 탑뷰는 (1, 1). 쿼터뷰에서 세로 이동을 느리게 보이게 하려면 (1, 0.6) 처럼 낮춘다")]
    [SerializeField] private Vector2 _axisScale = Vector2.one;

    [Tooltip("필드 범위 가장자리에서 이만큼 안쪽까지만 갈 수 있다. 아이콘 반지름 정도로 둔다")]
    [SerializeField] private float _boundsPadding = 0.3f;

    // ---------------------------------------------------------------------------------
    //  상호작용
    // ---------------------------------------------------------------------------------
    [Header("상호작용")]
    [Tooltip("이 반경 안에 들어온 대상 중 가장 가까운 것에 초점이 맞는다")]
    [SerializeField] private float _interactRadius = 1.2f;

    [Tooltip("상호작용 대상을 찾을 레이어")]
    [SerializeField] private LayerMask _interactableLayers = ~0;

    private Rigidbody2D _rigidbody;
    private Vector2 _moveInput;
    private readonly List<Collider2D> _hits = new List<Collider2D>();

    /// <summary>지금 초점이 맞은 대상. 없으면 null.</summary>
    public ExplorationInteractable Focused { get; private set; }

    /// <summary>초점 대상이 바뀔 때마다 불린다. 인자는 새 대상 (없으면 null).</summary>
    public event Action<ExplorationInteractable> OnFocusChanged;

    // =================================================================================
    //  생명주기
    // =================================================================================

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody2D>();

        // 탑뷰/쿼터뷰에는 중력도 회전도 없다. 인스펙터 설정 실수로 커서가 떨어지지 않게 여기서 고정한다.
        _rigidbody.gravityScale = 0f;
        _rigidbody.freezeRotation = true;

        if (_field == null) _field = FindAnyObjectByType<ExplorationField>();
        if (_field == null)
            Debug.LogError("[ExplorationCursor] 씬에 ExplorationField 가 없습니다.", this);
    }

    private void OnEnable()
    {
        if (InputManager.Input != null)
            InputManager.Input.Exploration.Interact.performed += HandleInteract;
    }

    private void OnDisable()
    {
        if (InputManager.Input != null)
            InputManager.Input.Exploration.Interact.performed -= HandleInteract;

        _moveInput = Vector2.zero;
        SetFocus(null);
    }

    private void Update()
    {
        if (IsLocked)
        {
            _moveInput = Vector2.zero;
            SetFocus(null);
            return;
        }

        _moveInput = InputManager.Input != null
            ? InputManager.Input.Exploration.Move.ReadValue<Vector2>()
            : Vector2.zero;

        SetFocus(FindNearestInteractable());
    }

    private void FixedUpdate()
    {
        Vector2 velocity = Vector2.Scale(_moveInput, _axisScale) * _moveSpeed;

        if (_field != null)
        {
            // 이번 물리 스텝에 도착할 자리를 범위 안으로 끌어들인 뒤, 그 자리로 가는 속도를 준다.
            // 위치를 직접 옮기지 않고 속도로 처리하므로 가구 Collider 와의 충돌은 물리가 그대로 해결한다.
            Vector2 next = _rigidbody.position + velocity * Time.fixedDeltaTime;
            next = _field.ClampToBounds(next, _boundsPadding);
            velocity = (next - _rigidbody.position) / Time.fixedDeltaTime;
        }

        _rigidbody.linearVelocity = velocity;
    }

    private bool IsLocked => _field == null || _field.IsInputLocked;

    // =================================================================================
    //  초점
    // =================================================================================

    /// <summary>
    /// 반경 안에서 지금 말을 걸 수 있는 대상 중 가장 가까운 것을 찾는다. 없으면 null.
    /// </summary>
    private ExplorationInteractable FindNearestInteractable()
    {
        Vector2 origin = transform.position;

        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(_interactableLayers);
        Physics2D.OverlapCircle(origin, _interactRadius, filter, _hits);

        ExplorationInteractable nearest = null;
        float nearestSqrDistance = float.MaxValue;

        foreach (Collider2D hit in _hits)
        {
            ExplorationInteractable candidate = hit.GetComponentInParent<ExplorationInteractable>();
            if (candidate == null || !candidate.isActiveAndEnabled) continue;
            if (!candidate.IsAvailable) continue;

            float sqrDistance = (hit.ClosestPoint(origin) - origin).sqrMagnitude;
            if (sqrDistance < nearestSqrDistance)
            {
                nearestSqrDistance = sqrDistance;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private void SetFocus(ExplorationInteractable target)
    {
        if (target == Focused) return;

        SetMarkerFocused(Focused, false);
        Focused = target;
        SetMarkerFocused(Focused, true);

        OnFocusChanged?.Invoke(Focused);
    }

    private static void SetMarkerFocused(ExplorationInteractable target, bool focused)
    {
        if (target == null) return;
        if (target.TryGetComponent(out ExplorationMarker marker)) marker.SetFocused(focused);
    }

    // =================================================================================
    //  상호작용
    // =================================================================================

    private void HandleInteract(InputAction.CallbackContext ctx)
    {
        if (IsLocked) return;
        if (Focused == null) return;

        Focused.TryInteract();
    }

    // =================================================================================
    //  에디터 표시
    // =================================================================================

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 1f);
        Gizmos.DrawWireSphere(transform.position, _interactRadius);
    }
}
