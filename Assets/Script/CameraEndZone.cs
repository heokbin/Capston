using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// GroundTilemap 기준으로 필드 전체 범위를 계산해 카메라 end zone으로 제공하는 클래스
/// </summary>
public class CameraEndZone : MonoBehaviour
{
    private static readonly string[] DefaultFieldNames =
    {
        "GroundTilemap"
    };

    [SerializeField] private bool _autoFindFieldObjects = true;
    [SerializeField] private Transform[] _fieldBoundsSources;

    private Bounds _worldBounds;
    private bool _hasBounds;

    /// <summary>
    /// 필드 전체 월드 Bounds
    /// </summary>
    public Bounds WorldBounds => _worldBounds;

    /// <summary>
    /// 유효한 end zone이 계산되었는지
    /// </summary>
    public bool HasBounds => _hasBounds;

    private void Awake()
    {
        RecalculateBounds();
    }

    private void Start()
    {
        if (!_hasBounds)
        {
            RecalculateBounds();
        }
    }

    /// <summary>
    /// 필드 오브젝트 기준으로 end zone Bounds를 다시 계산하는 함수
    /// </summary>
    public void RecalculateBounds()
    {
        _hasBounds = false;

        var sources = GetFieldSources();

        if (sources == null || sources.Length == 0)
        {
            return;
        }

        var initialized = false;

        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] == null)
            {
                continue;
            }

            var sourceBounds = GetWorldBounds(sources[i]);

            if (!initialized)
            {
                _worldBounds = sourceBounds;
                initialized = true;
                continue;
            }

            _worldBounds.Encapsulate(sourceBounds.min);
            _worldBounds.Encapsulate(sourceBounds.max);
        }

        _hasBounds = initialized;
    }

    private Transform[] GetFieldSources()
    {
        if (HasAssignedFieldSources())
        {
            return _fieldBoundsSources;
        }

        if (!_autoFindFieldObjects)
        {
            return _fieldBoundsSources;
        }

        var found = new Transform[DefaultFieldNames.Length];
        var count = 0;

        for (int i = 0; i < DefaultFieldNames.Length; i++)
        {
            var fieldTransform = FindFieldTransform(DefaultFieldNames[i]);
            if (fieldTransform == null)
            {
                continue;
            }

            found[count] = fieldTransform;
            count++;
        }

        if (count == 0)
        {
            return _fieldBoundsSources;
        }

        var result = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = found[i];
        }

        return result;
    }

    private static bool HasAssignedFieldSources(Transform[] sources)
    {
        if (sources == null || sources.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] != null)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasAssignedFieldSources()
    {
        return HasAssignedFieldSources(_fieldBoundsSources);
    }

    private static Transform FindFieldTransform(string fieldName)
    {
        var fieldObject = GameObject.Find(fieldName);
        if (fieldObject != null)
        {
            return fieldObject.transform;
        }

        var grid = FindFirstObjectByType<Grid>();
        if (grid == null)
        {
            return null;
        }

        for (int i = 0; i < grid.transform.childCount; i++)
        {
            var child = grid.transform.GetChild(i);
            if (child.name == fieldName)
            {
                return child;
            }
        }

        return null;
    }

    private static Bounds GetWorldBounds(Transform source)
    {
        var tilemap = source.GetComponent<Tilemap>();
        if (tilemap != null && TryGetTilemapWorldBounds(tilemap, out var tilemapBounds))
        {
            return tilemapBounds;
        }

        var renderer = source.GetComponent<Renderer>();
        if (renderer != null)
        {
            return renderer.bounds;
        }

        var collider = source.GetComponent<Collider2D>();
        if (collider != null)
        {
            return collider.bounds;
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
        RecalculateBounds();
    }

    private void OnDrawGizmosSelected()
    {
        if (!_hasBounds)
        {
            RecalculateBounds();
        }

        if (!_hasBounds)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.35f);
        Gizmos.DrawWireCube(_worldBounds.center, _worldBounds.size);
    }
#endif
}
