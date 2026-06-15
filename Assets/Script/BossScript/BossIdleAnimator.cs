using UnityEngine;

/// <summary>
/// 보스 idle 프레임을 반복 재생하는 간단한 스프라이트 애니메이터
/// </summary>
public class BossIdleAnimator : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _spriteRenderer;
    [SerializeField] private Sprite[] _idleFrames;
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
