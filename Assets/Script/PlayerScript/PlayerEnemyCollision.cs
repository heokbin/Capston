using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Player가 Enemy 공격에 맞았을 때 HP 감소와 피격 무적을 처리하는 클래스
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(PlayerHeartUI))]
public class PlayerEnemyCollision : MonoBehaviour
{
    [SerializeField] private int _maxHp = 5;
    [SerializeField] private int _damagePerHit = 1;
    [SerializeField] private float _invincibleDuration = 1.2f;
    [SerializeField] private float _blinkInterval = 0.08f;
    [SerializeField] private float _hitStopDuration = 0.07f;
    [SerializeField] private float _collisionCooldown = 0.25f;
    [SerializeField] private float _hitKnockbackForceX = 5f;
    [SerializeField] private float _hitKnockbackForceY = 1.5f;
    [SerializeField] private float _hitKnockbackDuration = 0.18f;
    [SerializeField] private float _hitInputLockDuration = 0.18f;

    private readonly List<Collider2D> _ignoredEnemyColliders = new List<Collider2D>();

    private Collider2D[] _playerColliders;
    private SpriteRenderer _playerRenderer;
    private Coroutine _invincibleRoutine;
    private PlayerVisualAnimator _visualAnimator;
    private PlayerJump _playerJump;
    private Rigidbody2D _rigidbody;
    private InputController _input;
    private float _baseGravityScale = 1f;
    private int _currentHp;
    private bool _isInvincible;
    private bool _isDead;
    private float _lastHitUnscaledTime = -999f;
    private float _hitKnockbackEndTime = -999f;
    private Vector2 _hitKnockbackVelocity;
    private Vector2 _lastHitSourcePosition;
    private bool _hasLastHitSourcePosition;

    /// <summary>
    /// 현재 플레이어 HP
    /// </summary>
    public int CurrentHp => _currentHp;
    public int MaxHp => _maxHp;

    /// <summary>
    /// 현재 피격 무적 상태인지
    /// </summary>
    public bool IsInvincible => _isInvincible;
    public bool IsDead => _isDead;
    public bool IsHitKnockbackActive => Time.time < _hitKnockbackEndTime;
    public Vector2 HitKnockbackVelocity => IsHitKnockbackActive ? _hitKnockbackVelocity : Vector2.zero;
    public bool HasLastHitSourcePosition => _hasLastHitSourcePosition;
    public Vector2 LastHitSourcePosition => _lastHitSourcePosition;

    private void Awake()
    {
        EnsureHeartUI();
        _currentHp = _maxHp;
        _playerColliders = GetComponentsInChildren<Collider2D>();
        _visualAnimator = GetComponent<PlayerVisualAnimator>();
        _playerJump = GetComponent<PlayerJump>();
        _rigidbody = GetComponent<Rigidbody2D>();
        _input = GetComponent<InputController>();
        if (_rigidbody != null)
        {
            _baseGravityScale = _rigidbody.gravityScale;
        }

        _playerRenderer = _visualAnimator != null
            ? _visualAnimator.VisualRenderer
            : GetComponent<SpriteRenderer>();
    }

#if UNITY_EDITOR
    private void Reset()
    {
        EnsureHeartUI();
    }

    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall -= EnsureHeartUI;
        UnityEditor.EditorApplication.delayCall += EnsureHeartUI;
    }
#endif

    private void EnsureHeartUI()
    {
        if (this == null || GetComponent<PlayerHeartUI>() != null)
        {
            return;
        }

        gameObject.AddComponent<PlayerHeartUI>();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryTakeHit(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryTakeHit(collision.collider);
    }

    private void TryTakeHit(Collider2D other)
    {
        var enemy = other != null ? other.GetComponentInParent<Enemy>() : null;
        if (enemy == null || enemy.IsDead)
        {
            return;
        }

        if (!TakeDamageFromEnemy(_damagePerHit, other.bounds.center))
        {
            return;
        }

        BossLearningMemory.RecordBossBodyContactHit();
    }

    /// <summary>
    /// 적 공격으로 인한 플레이어 피격 처리
    /// </summary>
    public bool TakeDamageFromEnemy(int damage)
    {
        return TakeDamageFromEnemy(damage, null);
    }

    public bool TakeDamageFromEnemy(int damage, Vector2? sourcePosition)
    {
        if (_isDead || damage <= 0)
        {
            return false;
        }

        if (_isInvincible)
        {
            return false;
        }

        if (Time.unscaledTime - _lastHitUnscaledTime < _collisionCooldown)
        {
            return false;
        }

        _lastHitUnscaledTime = Time.unscaledTime;
        _currentHp = Mathf.Max(0, _currentHp - damage);
        PlayerBehaviorTracker.Active?.RecordPlayerDamaged();
        BossLearningMemory.NotifyPlayerDamaged(damage);
        Debug.Log($"플레이어 피격: HP {_currentHp}/{_maxHp}", gameObject);

        if (_currentHp <= 0)
        {
            Die();
            return true;
        }

        ApplyHitKnockback(sourcePosition);
        _input?.LockInput(_hitInputLockDuration);

        if (HitStop.Instance != null)
        {
            HitStop.Instance.Trigger(_hitStopDuration);
        }

        if (_invincibleRoutine != null)
        {
            StopCoroutine(_invincibleRoutine);
        }

        _invincibleRoutine = StartCoroutine(InvincibleRoutine());
        return true;
    }

    private void ApplyHitKnockback(Vector2? sourcePosition)
    {
        if (_rigidbody == null)
        {
            return;
        }

        var directionX = GetKnockbackDirectionX(sourcePosition);
        if (sourcePosition.HasValue)
        {
            _lastHitSourcePosition = sourcePosition.Value;
            _hasLastHitSourcePosition = true;
        }

        _hitKnockbackVelocity = new Vector2(directionX * _hitKnockbackForceX, _hitKnockbackForceY);
        _hitKnockbackEndTime = Time.time + _hitKnockbackDuration;

        var velocity = _rigidbody.linearVelocity;
        velocity.x = _hitKnockbackVelocity.x;

        if (_playerJump != null && _playerJump.IsGrounded)
        {
            velocity.y = _hitKnockbackVelocity.y;
        }
        else
        {
            velocity.y = velocity.y < 0f ? _hitKnockbackVelocity.y : Mathf.Max(velocity.y, _hitKnockbackVelocity.y);
        }

        _rigidbody.linearVelocity = velocity;
        _playerJump?.ResolveGroundPenetration();
    }

    private float GetKnockbackDirectionX(Vector2? sourcePosition)
    {
        if (!sourcePosition.HasValue)
        {
            return transform.localScale.x >= 0f ? -1f : 1f;
        }

        var deltaX = transform.position.x - sourcePosition.Value.x;
        if (Mathf.Abs(deltaX) <= 0.01f)
        {
            return transform.localScale.x >= 0f ? -1f : 1f;
        }

        return deltaX > 0f ? 1f : -1f;
    }

    private IEnumerator InvincibleRoutine()
    {
        _isInvincible = true;
        SetEnemyCollisionIgnored(true);

        var endTime = Time.unscaledTime + _invincibleDuration;
        while (Time.unscaledTime < endTime)
        {
            SetRenderersEnabled(false);
            yield return new WaitForSecondsRealtime(_blinkInterval);
            SetRenderersEnabled(true);
            yield return new WaitForSecondsRealtime(_blinkInterval);
        }

        SetRenderersEnabled(true);
        SetEnemyCollisionIgnored(false);
        _isInvincible = false;
        _invincibleRoutine = null;
    }

    private void Die()
    {
        if (_isDead)
        {
            return;
        }

        _isDead = true;
        BossLearningMemory.NotifyPlayerDeath();

        if (_invincibleRoutine != null)
        {
            StopCoroutine(_invincibleRoutine);
            _invincibleRoutine = null;
        }

        _isInvincible = false;
        SetRenderersEnabled(true);
        SetEnemyCollisionIgnored(true);

        var playerCrouch = GetComponent<PlayerCrouch>();
        if (playerCrouch != null)
        {
            playerCrouch.ForceStandCollider();
        }

        _playerJump?.ResolveGroundPenetration();
        StopPlayerMotion();
        DisablePlayerControlScripts();
        _visualAnimator?.PlayDeathAnimation();
        GameOverRestartUI.Show();
    }

    private void StopPlayerMotion()
    {
        if (_rigidbody == null)
        {
            return;
        }

        _rigidbody.linearVelocity = Vector2.zero;
        _rigidbody.angularVelocity = 0f;
        _rigidbody.gravityScale = 0f;
        _rigidbody.constraints = RigidbodyConstraints2D.FreezeAll;
        _rigidbody.bodyType = RigidbodyType2D.Kinematic;
    }

    private void DisablePlayerControlScripts()
    {
        DisableIfExists<InputController>();
        DisableIfExists<PlayerMove>();
        DisableIfExists<PlayerJump>();
        DisableIfExists<PlayerDash>();
        DisableIfExists<PlayerCrouch>();
        DisableIfExists<PlayerShoot>();
        DisableIfExists<PlayerMeleeAttack>();
    }

    private void DisableIfExists<T>() where T : Behaviour
    {
        var component = GetComponent<T>();
        if (component != null)
        {
            component.enabled = false;
        }
    }

    private void SetEnemyCollisionIgnored(bool ignored)
    {
        if (ignored)
        {
            _ignoredEnemyColliders.Clear();

            var enemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyColliders = enemies[i].GetComponentsInChildren<Collider2D>();
                for (int j = 0; j < enemyColliders.Length; j++)
                {
                    SetCollisionIgnoredWithPlayer(enemyColliders[j], true);
                    _ignoredEnemyColliders.Add(enemyColliders[j]);
                }
            }

            return;
        }

        for (int i = 0; i < _ignoredEnemyColliders.Count; i++)
        {
            SetCollisionIgnoredWithPlayer(_ignoredEnemyColliders[i], false);
        }

        _ignoredEnemyColliders.Clear();
    }

    private void SetCollisionIgnoredWithPlayer(Collider2D enemyCollider, bool ignored)
    {
        if (enemyCollider == null)
        {
            return;
        }

        for (int i = 0; i < _playerColliders.Length; i++)
        {
            if (_playerColliders[i] != null)
            {
                Physics2D.IgnoreCollision(_playerColliders[i], enemyCollider, ignored);
            }
        }
    }

    private void SetRenderersEnabled(bool enabled)
    {
        if (_playerRenderer != null)
        {
            _playerRenderer.enabled = enabled;
        }
    }

    private void OnDisable()
    {
        SetRenderersEnabled(true);
        if (!_isDead)
        {
            SetEnemyCollisionIgnored(false);
        }
    }
}
