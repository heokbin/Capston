using UnityEngine;

/// <summary>
/// 1초마다 가중치에 따라 보스 이동 행동을 선택하는 클래스
/// </summary>
public class BossMovemetAI : MonoBehaviour
{
    private enum MovementAction
    {
        TowardPlayer,
        HoldPosition,
        AwayFromPlayer
    }

    [SerializeField] private BossControllerAI _controllerAI;
    [SerializeField] private float _decisionInterval = 1f;
    [SerializeField] private float _towardPlayerWeight = 60f;
    [SerializeField] private float _holdPositionWeight = 30f;
    [SerializeField] private float _awayFromPlayerWeight = 10f;

    private MovementAction _currentAction = MovementAction.HoldPosition;
    private float _nextDecisionTime;

    private void Awake()
    {
        if (_controllerAI == null)
        {
            _controllerAI = GetComponent<BossControllerAI>();
        }
    }

    public void TickMovement(Transform target)
    {
        if (_controllerAI == null || target == null)
        {
            return;
        }

        if (Time.time >= _nextDecisionTime)
        {
            _currentAction = PickMovementAction();
            _nextDecisionTime = Time.time + Mathf.Max(0.01f, _decisionInterval);
        }

        ApplyMovement(target);
    }

    public void StopMovement()
    {
        _controllerAI?.Stop();
    }

    private MovementAction PickMovementAction()
    {
        var towardWeight = Mathf.Max(0f, _towardPlayerWeight);
        var holdWeight = Mathf.Max(0f, _holdPositionWeight);
        var awayWeight = Mathf.Max(0f, _awayFromPlayerWeight);
        var totalWeight = towardWeight + holdWeight + awayWeight;

        if (totalWeight <= 0f)
        {
            return MovementAction.HoldPosition;
        }

        var randomWeight = Random.Range(0f, totalWeight);
        if (randomWeight < towardWeight)
        {
            return MovementAction.TowardPlayer;
        }

        randomWeight -= towardWeight;
        if (randomWeight < holdWeight)
        {
            return MovementAction.HoldPosition;
        }

        return MovementAction.AwayFromPlayer;
    }

    private void ApplyMovement(Transform target)
    {
        switch (_currentAction)
        {
            case MovementAction.TowardPlayer:
                _controllerAI.MoveToward(target);
                break;
            case MovementAction.AwayFromPlayer:
                _controllerAI.MoveAwayFrom(target);
                break;
            default:
                _controllerAI.Stop();
                break;
        }
    }
}
