using UnityEngine;

// =====================================================================================
//  ExplorationCamera
//
//  커서를 부드럽게 따라가는 직교 카메라. Main Camera 에 붙인다.
//
//  화면이 ExplorationField 의 범위 밖을 비추지 않도록 카메라 위치를 가둔다.
//  필드가 화면보다 작은 축은 따라가지 않고 필드 중심에 고정된다.
//  (방 하나가 화면에 다 들어오는 장소라면 카메라는 자연히 멈춰 있게 된다)
// =====================================================================================
[RequireComponent(typeof(Camera))]
public class ExplorationCamera : MonoBehaviour
{
    [Tooltip("따라갈 대상. 보통 ExplorationCursor")]
    [SerializeField] private Transform _target;

    [Tooltip("화면을 가둘 탐색 필드. 비워 두면 씬에서 찾는다")]
    [SerializeField] private ExplorationField _field;

    [Tooltip("따라붙는 데 걸리는 시간(초). 작을수록 바짝 붙는다. 0 이면 즉시 따라간다")]
    [SerializeField] private float _smoothTime = 0.15f;

    private Camera _camera;
    private Vector2 _velocity;

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        if (_field == null) _field = FindAnyObjectByType<ExplorationField>();
    }

    private void Start()
    {
        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (_target == null) return;

        Vector2 desired = ClampToField(_target.position);
        Vector2 current = transform.position;
        Vector2 next = _smoothTime > 0f
            ? Vector2.SmoothDamp(current, desired, ref _velocity, _smoothTime)
            : desired;

        transform.position = new Vector3(next.x, next.y, transform.position.z);
    }

    /// <summary>
    /// 부드러운 이동 없이 대상 위치로 바로 옮긴다. 씬 시작이나 장소 이동 직후에 쓴다.
    /// </summary>
    public void SnapToTarget()
    {
        if (_target == null) return;

        Vector2 position = ClampToField(_target.position);
        transform.position = new Vector3(position.x, position.y, transform.position.z);
        _velocity = Vector2.zero;
    }

    /// <summary>
    /// 카메라 중심을 "화면 가장자리가 필드 범위를 넘지 않는" 자리로 끌어들인다.
    /// </summary>
    private Vector2 ClampToField(Vector2 position)
    {
        if (_field == null) return position;

        Rect bounds = _field.Bounds;
        float halfHeight = _camera.orthographicSize;
        float halfWidth = halfHeight * _camera.aspect;

        position.x = ClampAxis(position.x, bounds.xMin, bounds.xMax, halfWidth);
        position.y = ClampAxis(position.y, bounds.yMin, bounds.yMax, halfHeight);
        return position;
    }

    private static float ClampAxis(float value, float min, float max, float halfView)
    {
        // 필드가 화면보다 좁은 축은 움직일 여지가 없으므로 가운데에 둔다.
        if (max - min <= halfView * 2f) return (min + max) * 0.5f;
        return Mathf.Clamp(value, min + halfView, max - halfView);
    }
}
