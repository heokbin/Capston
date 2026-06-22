using System.Collections;
using UnityEngine;

/// <summary>
/// BossJumpSlam 착지 시 양옆 바닥에서 가시를 솟구치게 하는 보조 스포너.
/// BossJumpSlam._groundSpikeSpawner에 연결되어 사용된다.
/// </summary>
public class BossGroundSpikeSpawner : MonoBehaviour
{
    [SerializeField] private Sprite _spikeSprite;
    // _spikesPerSide: 값을 늘리면 → 보스 좌·우 각각 더 많은 가시 생성.
    [SerializeField] private int _spikesPerSide = 3;
    // _spacing: 값을 늘리면 → 가시 간격·전체 범위↑.
    [SerializeField] private float _spacing = 1.2f;
    // _lifeTime: 값을 늘리면 → 가시가 바닥에 머무는 시간↑.
    [SerializeField] private float _lifeTime = 1.2f;
    // _size: 값을 키우면 → 가시 스프라이트 스케일↑.
    [SerializeField] private float _size = 3f;
    // _spikeY: 값을 올리면 → 가시 최종 Y 위치↑.
    [SerializeField] private float _spikeY = -1.5f;
    // _riseDuration / _riseDistance: 값을 키우면 → 솟아오르는 연출이 더 크고 느림.
    [SerializeField] private float _riseDuration = 0.18f;
    [SerializeField] private float _riseDistance = 0.7f;
    [SerializeField] private int _sortingOrder = -1;
    [SerializeField] private LayerMask _wallCheckLayer = ~0;
    [SerializeField] private float _wallCheckStartYOffset = 0.15f;
    [SerializeField] private float _wallCheckHeight = 1.1f;
    // _damage: 값을 올리면 → 한 웨이브당 가시 명중 피해↑. 웨이브당 1회만 적용.
    [SerializeField] private int _damage = 1;

    private bool _hasDamagedInCurrentWave;

    public void SpawnSpikes()
    {
        if (_spikeSprite == null || _spikesPerSide <= 0)
        {
            return;
        }

        _hasDamagedInCurrentWave = false;

        var spikesPerSide = _spikesPerSide + BossLearningMemory.GetJumpSlamSpikesPerSideBonus();

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 1; i <= spikesPerSide; i++)
            {
                var x = transform.position.x + side * _spacing * i;
                if (IsBlockedByWall(x))
                {
                    continue;
                }

                SpawnSpike(new Vector3(x, _spikeY, transform.position.z));
            }
        }
    }

    private void SpawnSpike(Vector3 targetPosition)
    {
        var spikeObject = new GameObject("BossGroundSpike");
        var renderer = spikeObject.AddComponent<SpriteRenderer>();
        renderer.sprite = _spikeSprite;
        renderer.sortingOrder = _sortingOrder;

        spikeObject.transform.rotation = Quaternion.Euler(0f, 0f, -90f);
        spikeObject.transform.localScale = Vector3.one * _size;
        spikeObject.transform.position = targetPosition + Vector3.down * _riseDistance;

        var collider = spikeObject.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.size = _spikeSprite.bounds.size;
        collider.offset = _spikeSprite.bounds.center;

        var damage = spikeObject.AddComponent<BossGroundSpikeDamage>();
        damage.Initialize(this);

        StartCoroutine(AnimateSpike(spikeObject, targetPosition));
    }

    public bool TryDamagePlayer(PlayerEnemyCollision playerHealth)
    {
        if (_hasDamagedInCurrentWave || playerHealth == null)
        {
            return false;
        }

        if (!playerHealth.TakeDamageFromEnemy(_damage, transform.position))
        {
            return false;
        }

        _hasDamagedInCurrentWave = true;
        BossLearningMemory.RecordJumpSlamHit();
        return true;
    }

    private IEnumerator AnimateSpike(GameObject spikeObject, Vector3 targetPosition)
    {
        var startPosition = spikeObject.transform.position;
        var timer = 0f;

        while (timer < _riseDuration)
        {
            timer += Time.deltaTime;
            var t = _riseDuration <= 0f ? 1f : Mathf.Clamp01(timer / _riseDuration);
            spikeObject.transform.position = Vector3.Lerp(startPosition, targetPosition, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        spikeObject.transform.position = targetPosition;

        if (_lifeTime > 0f)
        {
            yield return new WaitForSeconds(_lifeTime);
        }

        timer = 0f;
        while (timer < _riseDuration)
        {
            timer += Time.deltaTime;
            var t = _riseDuration <= 0f ? 1f : Mathf.Clamp01(timer / _riseDuration);
            spikeObject.transform.position = Vector3.Lerp(targetPosition, startPosition, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        Destroy(spikeObject);
    }

    private bool IsBlockedByWall(float x)
    {
        var origin = new Vector2(x, _spikeY + _wallCheckStartYOffset);
        var hit = Physics2D.Raycast(origin, Vector2.up, _wallCheckHeight, _wallCheckLayer);
        return hit.collider != null;
    }
}

/// <summary>
/// 개별 가시 트리거. BossGroundSpikeSpawner.TryDamagePlayer를 통해 웨이브당 1회 피해.
/// </summary>
public class BossGroundSpikeDamage : MonoBehaviour
{
    private BossGroundSpikeSpawner _spawner;

    public void Initialize(BossGroundSpikeSpawner spawner)
    {
        _spawner = spawner;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryDamagePlayer(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryDamagePlayer(other);
    }

    private void TryDamagePlayer(Collider2D other)
    {
        if (_spawner == null)
        {
            return;
        }

        var playerHealth = other != null ? other.GetComponentInParent<PlayerEnemyCollision>() : null;
        if (playerHealth == null)
        {
            return;
        }

        _spawner.TryDamagePlayer(playerHealth);
    }
}
