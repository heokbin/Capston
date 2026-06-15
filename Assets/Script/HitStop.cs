using UnityEngine;

/// <summary>
/// 짧은 시간 동안 Time.timeScale을 0으로 두어 히트스톱을 재생하는 클래스
/// </summary>
public class HitStop : MonoBehaviour
{
    private static HitStop _instance;

    [SerializeField] private float _defaultDuration = 0.07f;
    [SerializeField] private float _killDuration = 0.1f;

    private float _endUnscaledTime = -999f;
    private float _defaultFixedDeltaTime;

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
        _defaultFixedDeltaTime = Time.fixedDeltaTime;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
            RestoreTime();
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0f && Time.unscaledTime >= _endUnscaledTime)
        {
            RestoreTime();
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

        if (duration <= 0f)
        {
            return;
        }

        var newEnd = Time.unscaledTime + duration;
        if (newEnd > _endUnscaledTime)
        {
            _endUnscaledTime = newEnd;
        }

        Time.timeScale = 0f;
        Time.fixedDeltaTime = 0f;
    }

    private void RestoreTime()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = _defaultFixedDeltaTime;
        _endUnscaledTime = -999f;
    }
}
