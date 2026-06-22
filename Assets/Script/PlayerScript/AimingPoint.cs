using UnityEngine;

/// <summary>
/// 마우스 월드 위치를 기준으로 플레이어 조준 방향만 계산하는 클래스
/// </summary>
public class AimingPoint : MonoBehaviour
{
    [SerializeField] private Transform _origin;
    [SerializeField] private float _minAimDistance = 0.2f;

    /// <summary>
    /// 플레이어에서 조준 방향(정규화)
    /// </summary>
    public Vector2 AimDirection { get; private set; } = Vector2.right;

    private Transform _originTransform;

    private void Awake()
    {
        HideVisuals();

        _originTransform = _origin != null ? _origin : null;

        if (_originTransform == null)
        {
            var player = GameObject.Find("Player");
            if (player != null)
            {
                _originTransform = player.transform;
            }
        }

        if (_originTransform != null)
        {
            transform.SetParent(_originTransform, false);
            transform.localPosition = Vector3.zero;
        }
    }

    private void Update()
    {
        UpdateAim();
    }

    private void HideVisuals()
    {
        foreach (var renderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            renderer.enabled = false;
        }
    }

    private void UpdateAim()
    {
        var camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        if (_originTransform != null)
        {
            transform.localPosition = Vector3.zero;
        }

        var screenPos = Input.mousePosition;
        screenPos.z = Mathf.Abs(camera.transform.position.z);
        var mouseWorld = camera.ScreenToWorldPoint(screenPos);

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
}
