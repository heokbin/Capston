using UnityEngine;

/// <summary>
/// 보스 공격 AI와 이동 AI를 조율하는 최상위 판단 클래스
/// </summary>
[RequireComponent(typeof(BossAttackAI), typeof(BossMovemetAI), typeof(BossControllerAI))]
public class BossAI : MonoBehaviour
{
    [SerializeField] private Transform _target;
    [SerializeField] private BossAttackAI _attackAI;
    [SerializeField] private BossMovemetAI _movementAI;
    [SerializeField] private BossControllerAI _controllerAI;
    [SerializeField] private float _movementLockAfterAttack = 1f;

    private bool _wasAttackActive;
    private float _movementLockedUntil;

    public bool IsCommandActive => _attackAI != null && _attackAI.IsAttackActive;

    private void Awake()
    {
        if (_attackAI == null)
        {
            _attackAI = GetComponent<BossAttackAI>();
        }

        if (_movementAI == null)
        {
            _movementAI = GetComponent<BossMovemetAI>();
        }

        if (_controllerAI == null)
        {
            _controllerAI = GetComponent<BossControllerAI>();
        }

        RefreshTargetIfNeeded();
    }

    private void Update()
    {
        RefreshTargetIfNeeded();

        if (_target == null)
        {
            _controllerAI?.Stop();
            return;
        }

        var isAttackActive = _attackAI != null && _attackAI.IsAttackActive;
        if (isAttackActive)
        {
            if (!_wasAttackActive)
            {
                _controllerAI?.Stop();
            }

            _wasAttackActive = true;
            return;
        }

        if (_wasAttackActive)
        {
            _movementLockedUntil = Time.time + Mathf.Max(0f, _movementLockAfterAttack);
            _controllerAI?.Stop();
            _wasAttackActive = false;
        }

        if (Time.time < _movementLockedUntil)
        {
            _controllerAI?.Stop();
            return;
        }

        if (_attackAI != null && _attackAI.CanStartAttack)
        {
            _controllerAI?.Stop();
            if (_attackAI.TryStartAttack())
            {
                _wasAttackActive = true;
                return;
            }
        }

        _movementAI?.TickMovement(_target);
    }

    private void RefreshTargetIfNeeded()
    {
        if (_target != null)
        {
            return;
        }

        var player = GameObject.Find("Player");
        if (player != null)
        {
            _target = player.transform;
        }
    }
}
