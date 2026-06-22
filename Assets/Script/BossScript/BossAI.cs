using UnityEngine;

/// <summary>
/// 보스 AI 최상위 조율기. 매 프레임 "공격" vs "이동" 중 하나를 선택한다.
/// BossAttackAI(공격 선택)와 BossMovemetAI(이동 선택) 사이의 우선순위를 관리한다.
/// </summary>
[RequireComponent(typeof(BossAttackAI), typeof(BossMovemetAI), typeof(BossControllerAI))]
public class BossAI : MonoBehaviour
{
    // _target: 비워두면 → "Player" 오브젝트를 자동 탐색.
    // 다른 Transform을 지정하면 → 해당 대상을 추적·공격 대상으로 사용.
    [SerializeField] private Transform _target;

    [SerializeField] private BossAttackAI _attackAI;
    [SerializeField] private BossMovemetAI _movementAI;
    [SerializeField] private BossControllerAI _controllerAI;

    // _movementLockAfterAttack: 값을 늘리면 → 공격이 끝난 뒤 그만큼 더 오래 제자리에 멈춤(후딜).
    // 값을 0으로 줄이면 → 공격 직후 바로 이동 AI 또는 다음 공격 판단으로 넘어감.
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

    // Update 흐름: 공격 중 → 정지 / 공격 직후 → 후딜 / 후딜 종료 → 공격 시도 → 실패 시 이동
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
