using UnityEngine;



/// <summary>

/// 보스 공통 유틸리티. 스프라이트 좌우 반전과 AI 필수 컴포넌트 자동 부착을 담당한다.

/// 개별 공격 스크립트와 BossControllerAI가 FaceDirection / FaceTarget을 호출한다.

/// </summary>

[RequireComponent(typeof(BossAI), typeof(BossAttackAI), typeof(BossControllerAI))]

[RequireComponent(typeof(BossMovemetAI))]

public class BossController : MonoBehaviour

{

    // _spriteRenderer: 비워두면 → 같은 오브젝트의 SpriteRenderer를 자동 사용.

    // 다른 Renderer를 지정하면 → 해당 Renderer의 flipX로 방향 표시.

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



    // direction < 0 → flipX true(왼쪽), direction > 0 → flipX false(오른쪽).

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



    // BossControllerAI, BossAttackAI, BossMovemetAI, BossAI가 없으면 자동 추가.

    // 컴포넌트를 수동으로 제거하면 → 에디터 저장/재검증 시 다시 붙음.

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


