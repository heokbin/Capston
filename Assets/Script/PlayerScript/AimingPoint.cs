using UnityEngine;

/// <summary>
/// 마우스 월드 위치를 따라다니며, 플레이어 기준 조준 방향을 제공하는 클래스
/// </summary>
public class AimingPoint : MonoBehaviour
{
    [SerializeField] private Transform _origin;
    [SerializeField] private float _minAimDistance = 0.2f;

    /// <summary>
    /// 플레이어에서 Aiming Point까지의 정규화된 조준 방향
    /// </summary>
    public Vector2 AimDirection { get; private set; } = Vector2.right;

    private Transform _originTransform;

    private void Awake()
    {
        _originTransform = _origin != null ? _origin : null;

        if (_originTransform == null)
        {
            var player = GameObject.Find("Player");
            if (player != null)
            {
                _originTransform = player.transform;
            }
        }
    }

    private void Update()
    {
        UpdateAim();
    }

    /// <summary>
    /// 마우스 위치로 Aiming Point를 이동하고 조준 방향을 갱신하는 함수
    /// </summary>
    private void UpdateAim()
    {
        var camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        var screenPos = Input.mousePosition;
        screenPos.z = Mathf.Abs(camera.transform.position.z);
        var mouseWorld = camera.ScreenToWorldPoint(screenPos);
        mouseWorld.z = 0f;

        transform.position = mouseWorld;

        if (_originTransform == null)
        {
            AimDirection = Vector2.right;
            return;
        }

        var origin = (Vector2)_originTransform.position;
        var toAimPoint = (Vector2)mouseWorld - origin;

        if (toAimPoint.sqrMagnitude < _minAimDistance * _minAimDistance)
        {
            AimDirection = Vector2.right;
            return;
        }

        AimDirection = toAimPoint.normalized;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (_originTransform == null)
        {
            _originTransform = _origin;
        }

        if (_originTransform == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(_originTransform.position, transform.position);
    }
#endif
}
