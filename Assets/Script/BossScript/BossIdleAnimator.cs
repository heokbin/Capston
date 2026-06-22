using UnityEngine;

/// <summary>
/// 보스가 공격·이동 중이 아닐 때 idle 스프라이트를 반복 재생한다.
/// AI 판단과 무관하며, BossAI가 공격 중이면 공격 스크립트가 스프라이트를 덮어쓸 수 있다.
/// </summary>
public class BossIdleAnimator : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _spriteRenderer;

    // _idleFrames: 프레임 수를 늘리면 → idle 애니메이션이 더 풍부해짐.
    // 비우면 → idle 표시 없음(다른 스크립트 스프라이트만 사용).
    [SerializeField] private Sprite[] _idleFrames;

    // _frameRate: 값을 늘리면 → idle 애니메이션이 더 빠르게 재생.
    // 0 이하로 두면 → 첫 프레임만 고정 표시.
    [SerializeField] private float _frameRate = 8f;

    private void Awake()
    {
        if (_spriteRenderer == null)
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }
    }

    private void Update()
    {
        if (_spriteRenderer == null || _idleFrames == null || _idleFrames.Length == 0)
        {
            return;
        }

        if (_idleFrames.Length == 1 || _frameRate <= 0f)
        {
            _spriteRenderer.sprite = _idleFrames[0];
            return;
        }

        var frameIndex = Mathf.FloorToInt(Time.time * _frameRate) % _idleFrames.Length;
        _spriteRenderer.sprite = _idleFrames[frameIndex];
    }
}
