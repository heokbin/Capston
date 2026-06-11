using UnityEngine;

/// <summary>
/// 보스의 공통 바라보는 방향을 관리하는 클래스
/// </summary>
[RequireComponent(typeof(BossAI), typeof(BossAttackAI), typeof(BossControllerAI))]
[RequireComponent(typeof(BossMovemetAI))]
public class BossController : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _spriteRenderer;

    private void Awake()
    {
        if (_spriteRenderer == null)
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        EnsureAIComponents();
    }

#if UNITY_EDITOR
    private void Reset()
    {
        EnsureAIComponentsInEditor();
    }

    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall -= EnsureAIComponentsInEditor;
        UnityEditor.EditorApplication.delayCall += EnsureAIComponentsInEditor;
    }

    private void EnsureAIComponentsInEditor()
    {
        if (this == null)
        {
            return;
        }

        EnsureAIComponents();
    }
#endif

    public void FaceDirection(float direction)
    {
        if (_spriteRenderer == null || Mathf.Abs(direction) <= 0.01f)
        {
            return;
        }

        _spriteRenderer.flipX = direction < 0f;
    }

    public void FaceTarget(Transform target)
    {
        if (target == null)
        {
            return;
        }

        FaceDirection(target.position.x - transform.position.x);
    }

    private void EnsureAIComponents()
    {
        if (GetComponent<BossControllerAI>() == null)
        {
            gameObject.AddComponent<BossControllerAI>();
        }

        if (GetComponent<BossAttackAI>() == null)
        {
            gameObject.AddComponent<BossAttackAI>();
        }

        if (GetComponent<BossMovemetAI>() == null)
        {
            gameObject.AddComponent<BossMovemetAI>();
        }

        if (GetComponent<BossAI>() == null)
        {
            gameObject.AddComponent<BossAI>();
        }
    }
}
