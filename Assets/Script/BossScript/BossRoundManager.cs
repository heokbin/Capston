using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BossRoundManager : MonoBehaviour
{
    private const string ManagerObjectName = "BossRoundManager";

    [SerializeField] private float _nextRoundDelay = 2f;

    private Enemy _boss;
    private BossMovemetAI _movementAI;
    private PlayerBehaviorTracker _behaviorTracker;
    private PlayerEnemyCollision _playerHealth;
    private bool _roundCompleting;
    private bool _runComplete;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateManager()
    {
        if (FindFirstObjectByType<BossRoundManager>() != null)
        {
            return;
        }

        var managerObject = new GameObject(ManagerObjectName);
        DontDestroyOnLoad(managerObject);
        managerObject.AddComponent<BossRoundManager>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void Start()
    {
        ConfigureSceneReferences();
    }

    private void Update()
    {
        if (_runComplete)
        {
            return;
        }

        if (_boss == null || _playerHealth == null)
        {
            ConfigureSceneReferences();
            return;
        }

        if (_playerHealth.IsDead)
        {
            _roundCompleting = false;
            return;
        }

        if (!_roundCompleting && _boss.IsDead)
        {
            StartCoroutine(CompleteRoundRoutine());
        }
    }

    private void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            normal = { textColor = Color.white }
        };

        var profile = BossLearningMemory.LearnedProfile;
        var roundText = _runComplete
            ? "분석 완료: 5라운드 생존 데이터 확보"
            : $"Round {BossLearningMemory.CurrentRound}/{BossLearningMemory.MaxRounds}";
        GUI.Label(new Rect(24f, 64f, 520f, 32f), roundText, style);

        if (BossLearningMemory.CurrentRound > 1 || _runComplete)
        {
            GUI.Label(new Rect(24f, 92f, 520f, 32f), $"보스 분석: {profile.GetDominantStyle()} 플레이어 대응 중", style);
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _boss = null;
        _movementAI = null;
        _behaviorTracker = null;
        _playerHealth = null;
        _roundCompleting = false;
        ConfigureSceneReferences();
    }

    private void ConfigureSceneReferences()
    {
        var player = GameObject.Find("Player");
        _boss = FindFirstObjectByType<Enemy>();

        if (_boss != null)
        {
            _movementAI = _boss.GetComponent<BossMovemetAI>();
        }

        if (player == null)
        {
            return;
        }

        _playerHealth = player.GetComponent<PlayerEnemyCollision>();
        _behaviorTracker = player.GetComponent<PlayerBehaviorTracker>();
        if (_behaviorTracker == null)
        {
            _behaviorTracker = player.AddComponent<PlayerBehaviorTracker>();
        }

        if (_boss != null)
        {
            _behaviorTracker.SetBoss(_boss.transform);
        }
    }

    private IEnumerator CompleteRoundRoutine()
    {
        _roundCompleting = true;
        SaveRoundLearning();

        if (BossLearningMemory.CurrentRound >= BossLearningMemory.MaxRounds)
        {
            _runComplete = true;
            yield break;
        }

        yield return new WaitForSeconds(_nextRoundDelay);
        BossLearningMemory.AdvanceRound();
        var scene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(scene.buildIndex);
    }

    private void SaveRoundLearning()
    {
        if (_movementAI != null && _behaviorTracker != null)
        {
            _movementAI.CompleteLearningEpisode(_behaviorTracker.transform);
        }

        var profile = _behaviorTracker != null
            ? _behaviorTracker.CurrentRoundProfile
            : new PlayerBehaviorProfile();
        var qTable = _movementAI != null
            ? _movementAI.ExportRoundQTable()
            : null;

        BossLearningMemory.CompleteRound(profile, qTable);
    }
}
