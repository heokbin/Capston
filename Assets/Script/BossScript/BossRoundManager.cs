using System.Collections;

using System.Collections.Generic;

using UnityEngine;

using UnityEngine.SceneManagement;



/// <summary>
/// 5라운드 학습 루프 관리. 보스 사망 → 프로필·Q-table 저장 → 라운드 증가·씬 리로드 → RoundStartUI(다음 라운드 준비).
/// 플레이어 사망 → 이번 라운드 학습을 승리보다 약하게 병합, 재시작 시 같은 라운드 유지(진행 없음).
/// </summary>
public class BossRoundManager : MonoBehaviour

{

    private const string ManagerObjectName = "BossRoundManager";



    // 보스 처치 후 다음 라운드 준비 화면(RoundStartUI)으로 전환하기 전 대기.
    private const float NextRoundTransitionDelaySeconds = 2f;



    private Enemy _boss;

    private BossMovemetAI _movementAI;

    private PlayerBehaviorTracker _behaviorTracker;

    private PlayerEnemyCollision _playerHealth;

    private bool _roundCompleting;

    private bool _defeatLearningSaved;

    private bool _runComplete;

    private bool _awaitingRoundStart;

    private bool _awaitingRunCompleteSummary;



    private const float AnalysisPanelWidth = 480f;

    private const float AnalysisPanelPadding = 14f;

    private const float AnalysisPanelMargin = 16f;

    private const float AnalysisPanelTopOffset = 40f;

    private const float AnalysisLineSpacing = 6f;

    private static readonly Color AnalysisPanelBackground = new Color(0f, 0f, 0f, 0.72f);



    private static Texture2D _panelTexture;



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

        if (_runComplete || _awaitingRoundStart || _awaitingRunCompleteSummary)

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

            if (!_defeatLearningSaved)

            {

                _defeatLearningSaved = true;

                SavePartialRoundLearning();

            }



            _roundCompleting = false;

            return;

        }



        if (!_roundCompleting && _boss.IsDead)

        {

            // 보스 HP 0 → SaveRoundLearning → AdvanceRound → 같은 씬 재로드
            StartCoroutine(CompleteRoundRoutine());

        }

    }



    private void OnGUI()

    {

        if (_awaitingRoundStart || _awaitingRunCompleteSummary)

        {

            return;

        }



        var labelStyle = new GUIStyle(GUI.skin.label)

        {

            font = GameUIFont.Regular,

            fontSize = 20,

            wordWrap = true,

            normal = { textColor = Color.white }

        };



        var profile = BossLearningMemory.GetBlendedLearningProfile();

        var roundText = _runComplete

            ? "분석 완료: 5라운드 생존 데이터 확보"

            : $"Round {BossLearningMemory.CurrentRound}/{BossLearningMemory.MaxRounds}";



        var lines = new List<(string text, GUIStyle style)>

        {

            (roundText, labelStyle),

            ($"보스 분석: {profile.GetDominantStyle()} 플레이어 대응 중", labelStyle)

        };



        if (!string.IsNullOrEmpty(BossLearningMemory.LastCounterSummary))

        {

            lines.Add((BossLearningMemory.LastCounterSummary, labelStyle));

        }



        var axes = profile.GetStyleAxes();

        lines.Add(
            ($"공격 거리: {profile.GetRangeStyleBreakdown()} | 플레이: {profile.GetPostureStyle()}", labelStyle)
        );

        lines.Add(
            ($"위협 추정: {profile.GetPrimaryThreat()} | 근거리↔원거리 {axes.x:0.00} / 공중성 {axes.y:0.00}", labelStyle)
        );



        DrawTopRightAnalysisPanel(lines);

    }



    private static Texture2D GetPanelTexture()

    {

        if (_panelTexture == null)

        {

            _panelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);

            _panelTexture.SetPixel(0, 0, Color.white);

            _panelTexture.Apply();

        }



        return _panelTexture;

    }



    private void DrawTopRightAnalysisPanel(List<(string text, GUIStyle style)> lines)

    {

        var contentWidth = AnalysisPanelWidth - AnalysisPanelPadding * 2f;

        var contentHeight = 0f;



        for (var i = 0; i < lines.Count; i++)

        {

            contentHeight += lines[i].style.CalcHeight(new GUIContent(lines[i].text), contentWidth);



            if (i < lines.Count - 1)

            {

                contentHeight += AnalysisLineSpacing;

            }

        }



        var panelHeight = contentHeight + AnalysisPanelPadding * 2f;

        var panelX = Screen.width - AnalysisPanelWidth - AnalysisPanelMargin;

        var panelY = AnalysisPanelTopOffset;

        var panelRect = new Rect(panelX, panelY, AnalysisPanelWidth, panelHeight);



        var previousColor = GUI.color;

        GUI.color = AnalysisPanelBackground;

        GUI.DrawTexture(panelRect, GetPanelTexture());

        GUI.color = previousColor;



        var textX = panelX + AnalysisPanelPadding;

        var textY = panelY + AnalysisPanelPadding;



        foreach (var line in lines)

        {

            var lineHeight = line.style.CalcHeight(new GUIContent(line.text), contentWidth);

            GUI.Label(new Rect(textX, textY, contentWidth, lineHeight), line.text, line.style);

            textY += lineHeight + AnalysisLineSpacing;

        }

    }



    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)

    {

        _boss = null;

        _movementAI = null;

        _behaviorTracker = null;

        _playerHealth = null;

        _roundCompleting = false;

        _defeatLearningSaved = false;

        _awaitingRoundStart = false;

        _runComplete = false;

        _awaitingRunCompleteSummary = false;

        PauseManager.ResetForSceneLoad();

        BossLearningMemory.ResetRoundCombatTracking();

        ConfigureSceneReferences();

        StartCoroutine(ShowRoundStartWhenReady());

    }



    private IEnumerator ShowRoundStartWhenReady()

    {

        if (_runComplete)

        {

            yield break;

        }



        _awaitingRoundStart = true;

        yield return null;



        ConfigureSceneReferences();



        if (_boss == null)

        {

            _awaitingRoundStart = false;

            yield break;

        }



        var baseMaxHealth = _boss.BaseMaxHealth;

        var baseMoveSpeed = 3f;

        var controller = _boss.GetComponent<BossControllerAI>();

        if (controller != null)

        {

            baseMoveSpeed = controller.BaseMoveSpeed;

        }



        const float defaultAttackMin = 3f;

        const float defaultAttackMax = 7f;

        var showControls = BossLearningMemory.ShouldShowControlsBriefing;

        var bossBriefing = BossLearningMemory.BuildRoundStartBriefing(

            baseMaxHealth,

            baseMoveSpeed,

            defaultAttackMin,

            defaultAttackMax,

            useComparisonFormat: !showControls);



        BossLearningMemory.RecordRoundStartSnapshot(

            baseMaxHealth,

            baseMoveSpeed,

            defaultAttackMin,

            defaultAttackMax);



        RoundStartUI.Show(bossBriefing, showControls, () => { _awaitingRoundStart = false; });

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

            var baseMaxHealth = _boss != null ? _boss.BaseMaxHealth : 100;

            var baseMoveSpeed = 3f;

            var controller = _boss != null ? _boss.GetComponent<BossControllerAI>() : null;

            if (controller != null)

            {

                baseMoveSpeed = controller.BaseMoveSpeed;

            }



            const float defaultAttackMin = 3f;

            const float defaultAttackMax = 7f;



            BossLearningMemory.RecordRoundEndSnapshot(

                baseMaxHealth,

                baseMoveSpeed,

                defaultAttackMin,

                defaultAttackMax);



            _runComplete = true;

            _awaitingRunCompleteSummary = true;

            RunCompleteSummaryUI.Show(BossLearningMemory.BuildRunCompleteFullSummary());

            yield break;

        }



        if (_playerHealth != null)

        {

            BossLearningMemory.ApplyVictoryHealthBonus(_playerHealth.CurrentHp);

        }



        yield return new WaitForSecondsRealtime(NextRoundTransitionDelaySeconds);

        BossLearningMemory.AdvanceRound();

        yield return null;

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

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



    private void SavePartialRoundLearning()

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



        BossLearningMemory.CompletePartialRound(profile, qTable);

    }



    public static void ResetRunProgress()
    {
        var manager = FindFirstObjectByType<BossRoundManager>();
        if (manager == null)
        {
            return;
        }

        manager._runComplete = false;
        manager._awaitingRunCompleteSummary = false;
        manager._awaitingRoundStart = false;
        manager._roundCompleting = false;
        manager._defeatLearningSaved = false;
    }

}


