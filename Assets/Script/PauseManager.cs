using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// HitStop·메뉴 일시정지·라운드 전환 UI 등 timeScale 정지 요청을 한곳에서 관리하는 클래스.
/// </summary>
public class PauseManager : MonoBehaviour
{
    private const string ManagerObjectName = "PauseManager";

    [System.Flags]
    private enum PauseSource
    {
        None = 0,
        HitStop = 1 << 0,
        Menu = 1 << 1,
        RoundStart = 1 << 2
    }

    private static PauseManager _instance;

    private PauseSource _activePauses;
    private float _defaultFixedDeltaTime;
    private float _hitStopEndUnscaledTime = -999f;

    public static bool IsGamePaused => _instance != null && _instance._activePauses != PauseSource.None;

    public static bool IsMenuPauseOpen =>
        _instance != null && (_instance._activePauses & PauseSource.Menu) != 0;

    public static bool BlocksGameplayInput => IsGamePaused;

    public static bool ShouldSuppressCameraShake =>
        IsMenuPauseOpen || RoundStartUI.IsVisible || RunCompleteSummaryUI.IsVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateManager()
    {
        if (_instance != null)
        {
            return;
        }

        var managerObject = new GameObject(ManagerObjectName);
        _instance = managerObject.AddComponent<PauseManager>();
        DontDestroyOnLoad(managerObject);
    }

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

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void Update()
    {
        UpdateHitStop();
        HandleMenuToggleInput();
    }

    public static void RequestHitStop(float duration)
    {
        if (_instance == null || duration <= 0f)
        {
            return;
        }

        var newEnd = Time.unscaledTime + duration;
        if (newEnd > _instance._hitStopEndUnscaledTime)
        {
            _instance._hitStopEndUnscaledTime = newEnd;
        }

        _instance._activePauses |= PauseSource.HitStop;
        _instance.ApplyTimeScale();
    }

    public static void OpenMenuPause()
    {
        if (_instance == null || IsMenuPauseOpen || !CanToggleMenuPause())
        {
            return;
        }

        _instance._activePauses |= PauseSource.Menu;
        _instance.ApplyTimeScale();
        StopAllCameraShake();
        PauseMenuUI.Show();
    }

    public static void CloseMenuPause()
    {
        if (_instance == null || !IsMenuPauseOpen)
        {
            return;
        }

        _instance._activePauses &= ~PauseSource.Menu;
        PauseMenuUI.Hide();
        _instance.ApplyTimeScale();
    }

    public static void BeginRoundStartPause()
    {
        if (_instance == null)
        {
            return;
        }

        _instance._activePauses |= PauseSource.RoundStart;
        _instance.ApplyTimeScale();
        StopAllCameraShake();
    }

    public static void EndRoundStartPause()
    {
        if (_instance == null)
        {
            return;
        }

        _instance._activePauses &= ~PauseSource.RoundStart;
        _instance.ApplyTimeScale();
    }

    public static void ResetForSceneLoad()
    {
        if (_instance == null)
        {
            return;
        }

        // 라운드 시작·런 완료 요약 UI가 떠 있는 동안에는 일시정지를 풀지 않는다.
        if (RoundStartUI.IsVisible || RunCompleteSummaryUI.IsVisible)
        {
            PauseMenuUI.Hide();
            return;
        }

        _instance._activePauses = PauseSource.None;
        _instance._hitStopEndUnscaledTime = -999f;
        PauseMenuUI.Hide();
        _instance.ApplyTimeScale();
    }

    private static bool CanToggleMenuPause()
    {
        if (GameOverRestartUI.IsVisible || RoundStartUI.IsVisible || RunCompleteSummaryUI.IsVisible)
        {
            return false;
        }

        return !IsPlayerDead();
    }

    private static bool IsPlayerDead()
    {
        var player = GameObject.Find("Player");
        if (player == null)
        {
            return false;
        }

        var health = player.GetComponent<PlayerEnemyCollision>();
        return health != null && health.IsDead;
    }

    private void HandleMenuToggleInput()
    {
        if (!Input.GetKeyDown(KeyCode.Escape))
        {
            return;
        }

        if (IsMenuPauseOpen)
        {
            CloseMenuPause();
            return;
        }

        if (CanToggleMenuPause())
        {
            OpenMenuPause();
        }
    }

    private void UpdateHitStop()
    {
        if ((_activePauses & PauseSource.HitStop) == 0)
        {
            return;
        }

        if (Time.unscaledTime < _hitStopEndUnscaledTime)
        {
            return;
        }

        _activePauses &= ~PauseSource.HitStop;
        _hitStopEndUnscaledTime = -999f;
        ApplyTimeScale();
    }

    private static void StopAllCameraShake()
    {
        var cameraFollow = FindFirstObjectByType<CameraFollow>();
        if (cameraFollow != null)
        {
            cameraFollow.StopShake();
        }
    }

    private void ApplyTimeScale()
    {
        if (_activePauses != PauseSource.None)
        {
            Time.timeScale = 0f;
            Time.fixedDeltaTime = 0f;
            return;
        }

        Time.timeScale = 1f;
        Time.fixedDeltaTime = _defaultFixedDeltaTime;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RoundStartUI.ForceClose();
        RunCompleteSummaryUI.ForceClose();
        ResetForSceneLoad();
    }
}
