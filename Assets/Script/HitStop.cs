using UnityEngine;

/// <summary>
/// 짧은 시간 동안 PauseManager를 통해 히트스톱을 재생하는 클래스
/// </summary>
public class HitStop : MonoBehaviour
{
    private static HitStop _instance;

    [SerializeField] private float _defaultDuration = 0.07f;
    [SerializeField] private float _killDuration = 0.1f;

    /// <summary>
    /// 씬에 존재하는 HitStop 인스턴스
    /// </summary>
    public static HitStop Instance => _instance;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// 적 처치 시 히트스톱 (할로우 나이트식 마이크로 포즈)
    /// </summary>
    public void TriggerOnKill(float duration = -1f)
    {
        if (duration < 0f)
        {
            duration = _killDuration;
        }

        Trigger(duration);
    }

    /// <summary>
    /// 히트스톱을 발동하는 함수
    /// </summary>
    /// <param name="duration">정지 시간(초, unscaled)</param>
    public void Trigger(float duration = -1f)
    {
        if (duration < 0f)
        {
            duration = _defaultDuration;
        }

        PauseManager.RequestHitStop(duration);
    }
}
