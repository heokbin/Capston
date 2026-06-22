using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Dead zone + damping으로 플레이어를 따라가며 필드 end zone 안에서만 카메라를 이동시키는 클래스
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform _target;
    [SerializeField] private CameraEndZone _endZone;
    [SerializeField] private Transform _boundsSource;

    [Header("Dead Zone (월드 단위)")]
    [SerializeField] private Vector2 _deadZoneSize = new Vector2(0.5f, 0.5f);

    [Header("Damping (값이 클수록 카메라가 더 천천히 따라감)")]
    [SerializeField] private float _dampingX = 0.2f;
    [SerializeField] private float _dampingY = 0.2f;
    [SerializeField] private float _recenterDampingX = 0.35f;

    [SerializeField] private bool _followY = true;
    [SerializeField] private Vector3 _offset = new Vector3(0f, 0f, -10f);

    [Header("Bounds Adjustment (월드 단위)")]
    [SerializeField] private float _leftBoundsPadding = 0f;
    [SerializeField] private float _topBoundsPadding = 0.5f;

    [Header("Shake")]
    [SerializeField] private float _defaultShakeDuration = 0.18f;
    [SerializeField] private float _defaultShakeMagnitude = 0.18f;

    private Camera _camera;
    private InputController _input;
    private float _minX;
    private float _maxX;
    private float _minY;
    private float _maxY;
    private bool _hasBounds;
    private Vector3 _velocity;
    private Vector3 _shakeOffset;
    private float _shakeStartTime = -999f;
    private float _shakeDuration;
    private float _shakeMagnitude;
    private int _boundsRetryCount;
    private int _lastScreenWidth;
    private int _lastScreenHeight;

    private const int MaxBoundsRetryCount = 10;

    private void Awake()
    {
        _camera = GetComponent<Camera>();

        if (_target == null)
        {
            var player = GameObject.Find("Player");
            if (player != null)
            {
                _target = player.transform;
            }
        }

        if (_endZone == null)
        {
            _endZone = FindFirstObjectByType<CameraEndZone>();
        }

        if (_boundsSource == null && _endZone == null)
        {
            var ground = GameObject.Find("Ground");
            if (ground != null)
            {
                _boundsSource = ground.transform;
            }
        }

        RecalculateBounds();
    }

    private void Start()
    {
        RecalculateBounds();
        CacheScreenSize();

        if (_target != null)
        {
            _input = _target.GetComponent<InputController>();
            SnapToTargetImmediate();
        }
    }

    private void LateUpdate()
    {
        if (_target == null)
        {
            return;
        }

        TryRefreshBounds();

        var basePosition = transform.position - _shakeOffset;
        if (!IsValidPosition(basePosition))
        {
            basePosition = GetFallbackPosition();
            _velocity = Vector3.zero;
        }

        _shakeOffset = Vector3.zero;

        var desiredPos = CalculateDesiredPosition(basePosition);
        desiredPos = ApplyBounds(desiredPos);
        desiredPos.z = _offset.z;

        var currentPos = basePosition;
        var smoothTimeX = Mathf.Max(0.0001f, IsPlayerStopped() ? _recenterDampingX : _dampingX);
        var smoothTimeY = Mathf.Max(0.0001f, _dampingY);

        currentPos.x = Mathf.SmoothDamp(currentPos.x, desiredPos.x, ref _velocity.x, smoothTimeX);
        currentPos.y = _followY
            ? Mathf.SmoothDamp(currentPos.y, desiredPos.y, ref _velocity.y, smoothTimeY)
            : basePosition.y;
        currentPos.z = desiredPos.z;

        if (!IsValidPosition(currentPos))
        {
            currentPos = GetFallbackPosition();
            _velocity = Vector3.zero;
        }

        _shakeOffset = GetShakeOffset();
        var finalPosition = currentPos + _shakeOffset;
        finalPosition = ApplyBounds(finalPosition);

        if (!IsValidPosition(finalPosition))
        {
            finalPosition = ApplyBounds(GetFallbackPosition());
            _shakeOffset = Vector3.zero;
        }
        else
        {
            _shakeOffset = finalPosition - currentPos;
        }

        transform.position = finalPosition;
    }

    private void TryRefreshBounds()
    {
        if (HasScreenSizeChanged())
        {
            RecalculateBounds();
            CacheScreenSize();
            return;
        }

        if (_hasBounds || _boundsRetryCount >= MaxBoundsRetryCount)
        {
            return;
        }

        _boundsRetryCount++;
        RecalculateBounds();
    }

    private bool HasScreenSizeChanged()
    {
        return _lastScreenWidth != Screen.width || _lastScreenHeight != Screen.height;
    }

    private void CacheScreenSize()
    {
        _lastScreenWidth = Screen.width;
        _lastScreenHeight = Screen.height;
    }

    private Vector3 GetFallbackPosition()
    {
        if (_target == null)
        {
            return new Vector3(0f, 0f, _offset.z);
        }

        return ApplyBounds(_target.position + _offset);
    }

    private static bool IsValidPosition(Vector3 position)
    {
        return float.IsFinite(position.x)
            && float.IsFinite(position.y)
            && float.IsFinite(position.z);
    }

    /// <summary>
    /// 시작 시 플레이어 위치에 맞춰 카메라를 즉시 정렬하는 함수
    /// </summary>
    private void SnapToTargetImmediate()
    {
        var pos = _target.position + _offset;
        pos = ApplyBounds(pos);
        transform.position = pos;
        _velocity = Vector3.zero;
    }

    public void Shake()
    {
        Shake(_defaultShakeDuration, _defaultShakeMagnitude);
    }

    public void Shake(float duration, float magnitude)
    {
        _shakeDuration = Mathf.Max(0.001f, duration);
        _shakeMagnitude = Mathf.Max(0f, magnitude);
        _shakeStartTime = Time.unscaledTime;
    }

    public void StopShake()
    {
        _shakeMagnitude = 0f;
        _shakeStartTime = -999f;
        _shakeOffset = Vector3.zero;
    }

    /// <summary>
    /// Dead zone 또는 정중앙 정렬을 적용한 카메라 목표 위치를 계산하는 함수
    /// </summary>
    private Vector3 CalculateDesiredPosition(Vector3 camPos)
    {
        var playerPos = _target.position;

        if (IsPlayerStopped())
        {
            return new Vector3(playerPos.x, _followY ? playerPos.y : camPos.y, camPos.z);
        }

        var deadHalfX = _deadZoneSize.x * 0.5f;
        var deadHalfY = _deadZoneSize.y * 0.5f;

        var deltaX = playerPos.x - camPos.x;
        var shiftX = 0f;

        if (deltaX > deadHalfX)
        {
            shiftX = deltaX - deadHalfX;
        }
        else if (deltaX < -deadHalfX)
        {
            shiftX = deltaX + deadHalfX;
        }

        var shiftY = 0f;
        if (_followY)
        {
            var deltaY = playerPos.y - camPos.y;

            if (deltaY > deadHalfY)
            {
                shiftY = deltaY - deadHalfY;
            }
            else if (deltaY < -deadHalfY)
            {
                shiftY = deltaY + deadHalfY;
            }
        }

        return camPos + new Vector3(shiftX, shiftY, 0f);
    }

    private Vector3 GetShakeOffset()
    {
        if (PauseManager.ShouldSuppressCameraShake)
        {
            return Vector3.zero;
        }

        if (_shakeMagnitude <= 0f || Time.unscaledTime >= _shakeStartTime + _shakeDuration)
        {
            return Vector3.zero;
        }

        var progress = Mathf.Clamp01((Time.unscaledTime - _shakeStartTime) / _shakeDuration);
        var strength = (1f - progress) * _shakeMagnitude;
        var randomOffset = Random.insideUnitCircle * strength;
        return new Vector3(randomOffset.x, randomOffset.y, 0f);
    }

    /// <summary>
    /// 플레이어가 좌우 이동을 멈췄는지 확인하는 함수
    /// </summary>
    private bool IsPlayerStopped()
    {
        if (_input == null)
        {
            return false;
        }

        return Mathf.Approximately(_input.HorizontalInput, 0f);
    }

    /// <summary>
    /// 필드 end zone 안으로 카메라 위치를 제한하는 함수
    /// </summary>
    private Vector3 ApplyBounds(Vector3 position)
    {
        if (!_hasBounds || !AreBoundsValid())
        {
            return position;
        }

        position.x = Mathf.Clamp(position.x, _minX, _maxX);

        if (_followY)
        {
            position.y = Mathf.Clamp(position.y, _minY, _maxY);
        }

        return position;
    }

    private bool AreBoundsValid()
    {
        return float.IsFinite(_minX)
            && float.IsFinite(_maxX)
            && float.IsFinite(_minY)
            && float.IsFinite(_maxY)
            && _minX <= _maxX
            && _minY <= _maxY;
    }

    /// <summary>
    /// end zone(또는 지정한 오브젝트)과 카메라 시야를 기준으로 이동 한계를 계산하는 함수
    /// </summary>
    private void RecalculateBounds()
    {
        if (_camera == null || !_camera.orthographic)
        {
            _hasBounds = false;
            return;
        }

        if (_endZone == null)
        {
            _endZone = FindFirstObjectByType<CameraEndZone>();
        }

        Bounds bounds;

        if (_endZone != null)
        {
            _endZone.RecalculateBounds();

            if (!_endZone.HasBounds)
            {
                _hasBounds = false;
                return;
            }

            bounds = _endZone.WorldBounds;
        }
        else if (_boundsSource != null)
        {
            bounds = GetWorldBounds(_boundsSource);
        }
        else
        {
            _hasBounds = false;
            return;
        }
        var halfHeight = _camera.orthographicSize;
        var halfWidth = halfHeight * _camera.aspect;

        if (!float.IsFinite(halfHeight) || !float.IsFinite(halfWidth) || halfHeight <= 0f)
        {
            _hasBounds = false;
            return;
        }

        _minX = bounds.min.x + halfWidth - _leftBoundsPadding;
        _maxX = bounds.max.x - halfWidth;
        _minY = bounds.min.y + halfHeight;
        _maxY = bounds.max.y - halfHeight - _topBoundsPadding;

        if (_minX > _maxX)
        {
            var centerX = bounds.center.x;
            _minX = centerX;
            _maxX = centerX;
        }

        if (_minY > _maxY)
        {
            var centerY = bounds.center.y;
            _minY = centerY;
            _maxY = centerY;
        }

        _hasBounds = AreBoundsValid();
    }

    /// <summary>
    /// 한계선 기준 오브젝트의 월드 Bounds를 가져오는 함수
    /// </summary>
    private static Bounds GetWorldBounds(Transform source)
    {
        var tilemap = source.GetComponent<Tilemap>();
        if (tilemap != null && TryGetTilemapWorldBounds(tilemap, out var tilemapBounds))
        {
            return tilemapBounds;
        }

        var collider = source.GetComponent<Collider2D>();
        if (collider != null)
        {
            return collider.bounds;
        }

        var renderer = source.GetComponent<Renderer>();
        if (renderer != null)
        {
            return renderer.bounds;
        }

        var bounds = new Bounds(source.position, Vector3.zero);
        var scale = source.lossyScale;
        bounds.Encapsulate(source.position + new Vector3(scale.x * 0.5f, scale.y * 0.5f, 0f));
        bounds.Encapsulate(source.position - new Vector3(scale.x * 0.5f, scale.y * 0.5f, 0f));
        return bounds;
    }

    private static bool TryGetTilemapWorldBounds(Tilemap tilemap, out Bounds bounds)
    {
        bounds = default;

        tilemap.CompressBounds();
        var cellBounds = tilemap.cellBounds;
        var initialized = false;
        var min = Vector3Int.zero;
        var max = Vector3Int.zero;

        foreach (var position in cellBounds.allPositionsWithin)
        {
            if (!tilemap.HasTile(position))
            {
                continue;
            }

            if (!initialized)
            {
                min = position;
                max = position;
                initialized = true;
                continue;
            }

            min = Vector3Int.Min(min, position);
            max = Vector3Int.Max(max, position);
        }

        if (!initialized)
        {
            return false;
        }

        var bottomLeft = GetTileCorner(tilemap, new Vector3Int(min.x, min.y, min.z), -1f, -1f);
        var bottomRight = GetTileCorner(tilemap, new Vector3Int(max.x, min.y, min.z), 1f, -1f);
        var topLeft = GetTileCorner(tilemap, new Vector3Int(min.x, max.y, min.z), -1f, 1f);
        var topRight = GetTileCorner(tilemap, new Vector3Int(max.x, max.y, min.z), 1f, 1f);

        bounds = new Bounds(bottomLeft, Vector3.zero);
        bounds.Encapsulate(bottomRight);
        bounds.Encapsulate(topLeft);
        bounds.Encapsulate(topRight);
        return true;
    }

    private static Vector3 GetTileCorner(Tilemap tilemap, Vector3Int cell, float xSign, float ySign)
    {
        var center = tilemap.GetCellCenterWorld(cell);
        var halfCellX = tilemap.transform.TransformVector(new Vector3(tilemap.cellSize.x * 0.5f, 0f, 0f));
        var halfCellY = tilemap.transform.TransformVector(new Vector3(0f, tilemap.cellSize.y * 0.5f, 0f));
        return center + halfCellX * xSign + halfCellY * ySign;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_camera == null)
        {
            _camera = GetComponent<Camera>();
        }

        RecalculateBounds();
    }

    private void OnDrawGizmosSelected()
    {
        if (_camera == null)
        {
            _camera = GetComponent<Camera>();
        }

        if (_camera == null)
        {
            return;
        }

        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
        Gizmos.DrawWireCube(transform.position, new Vector3(_deadZoneSize.x, _deadZoneSize.y, 0f));

        if (_endZone == null)
        {
            _endZone = FindFirstObjectByType<CameraEndZone>();
        }

        if (_endZone != null && _hasBounds)
        {
            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.25f);
            var center = new Vector3((_minX + _maxX) * 0.5f, (_minY + _maxY) * 0.5f, 0f);
            Gizmos.DrawWireCube(center, new Vector3(_maxX - _minX, _maxY - _minY, 0f));
        }
    }
#endif
}
