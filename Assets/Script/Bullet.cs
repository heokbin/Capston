using UnityEngine;

/// <summary>
/// 발사된 총알 이동 및 충돌 처리
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    private const int BulletDamage = 2;

    private Rigidbody2D _rigid;
    private Transform _owner;
    private Vector2 _spawnPosition;
    private Vector2 _direction;
    private float _speed;
    private float _maxRange;

    private void Awake()
    {
        _rigid = GetComponent<Rigidbody2D>();
        _rigid.bodyType = RigidbodyType2D.Kinematic;
        _rigid.gravityScale = 0f;
        _rigid.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    private void FixedUpdate()
    {
        if (_speed > 0f)
        {
            var nextPos = _rigid.position + _direction * (_speed * Time.fixedDeltaTime);
            _rigid.MovePosition(nextPos);
        }

        if (_maxRange <= 0f)
        {
            return;
        }

        var traveled = Vector2.Distance(_spawnPosition, _rigid.position);
        if (traveled >= _maxRange)
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 총알 초기 설정
    /// </summary>
    public void Init(Transform owner, Vector2 direction, float speed, float maxRange)
    {
        _owner = owner;
        _maxRange = maxRange;
        _speed = speed;
        _direction = direction.normalized;
        _spawnPosition = _rigid.position;

        var angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_owner != null && other.transform.IsChildOf(_owner))
        {
            return;
        }

        if (_owner != null && other.attachedRigidbody != null && other.attachedRigidbody.transform == _owner)
        {
            return;
        }

        if (other.GetComponent<Bullet>() != null)
        {
            return;
        }

        var enemy = other.GetComponent<Enemy>();
        if (enemy != null)
        {
            var killed = enemy.TakeDamage(BulletDamage);
            PlayerBehaviorTracker.Active?.RecordBossBulletHit();
            if (killed)
            {
                HitStop.Instance?.TriggerOnKill();
            }

            Debug.Log($"총알 적중: Enemy ({BulletDamage})", other.gameObject);
            Destroy(gameObject);
            return;
        }

        Debug.Log($"총알 적중: {other.name}", other.gameObject);
        Destroy(gameObject);
    }
}
