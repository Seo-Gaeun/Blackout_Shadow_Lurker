using System.Collections.Generic;
using UnityEngine;

public enum MonsterState
{
    Patrol,															// 미로 자유 배회 상태
    Chase,															// 빛 OFF 또는 등졌을 때 플레이어 습격 상태
    Flee															// 손전등 빛을 피해 도망치는 상태
}

public class MonsterAI : MonoBehaviour
{
    [Header("1. 괴물 이동 속도")]
    public float patrolSpeed = 2.2f;								// 평소 배회 속도 (플레이어 걷기보다 약간 느림)
    public float chaseSpeed = 4.2f;									// 습격 추적 속도 (긴장감 있는 빠른 속도)
    public float fleeSpeed = 4.8f;									// 빛을 피해 도망치는 속도

    [Header("2. 시야 및 빛 판정")]
    public float monsterSightRange = 14.0f;							// 괴물 시야 거리
    public float monsterSightAngle = 70.0f;							// 괴물 정면 시야 반각 (좌우 총 140도)
    public float flashlightReactAngle = 35.0f;						// 플레이어 손전등 빛 판정 반각
    public float loseSightTime = 3.0f;								// 시야에서 놓친 후 배회 복귀까지 대기 시간

    [Header("3. 현재 상태 (디버그 확인용)")]
    public MonsterState currentState = MonsterState.Patrol;			// 현재 AI 상태

    [Header("4. 괴물 3D 사운드")]
    public AudioClip monsterFootstepClip;							// 괴물 발소리 (monster footstep)
    public AudioClip monsterAttackClip;								// 괴물 공격음 (monster attect)

    private AudioSource audioSource;								// 3D 거리 감쇠 사운드 소스
    private float monsterStepTimer = 0f;							// 괴물 발소리 타이머 (애니메이션 없을 때 예비용)
    private int lastStepHalf = -1;									// Walk/Run 애니메이션 발걸음 반주기 추적용

    private MazeGenerator mazeGenerator;							// 미로 벽/좌표 참조
    private Transform playerTransform;								// 플레이어 위치 참조
    private FirstPersonController playerController;					// 플레이어 손전등 상태 및 게임오버 참조
    private Animator animator;										// 괴물 Animator 컴포넌트

    private Vector2Int currentCell;									// 현재 밟고 있는 미로 칸
    private Vector2Int prevCell;									// 직전에 밟았던 미로 칸 (U턴 방지)
    private Vector3 targetWorldPos;									// 현재 이동 목표 월드 좌표
    private bool hasTarget = false;									// 목표 좌표 설정 여부
    private float lastSeenTimer = 0f;								// 플레이어를 마지막으로 본 후 경과 시간
    private string currentAnimName = "";							// 현재 재생 중인 애니메이션 이름
    private float fleeHitTimer = 0f;								// 빛 피격(Get hit) 연출 타이머

    /// <summary>
    /// 미로 생성기에서 괴물 소환 직후 초기화
    /// </summary>
    public void Initialize(MazeGenerator generator, Transform player)
    {
        mazeGenerator = generator;
        playerTransform = player;
        if (player != null)
        {
            playerController = player.GetComponent<FirstPersonController>();
        }
        animator = GetComponentInChildren<Animator>();

        // 3D 거리 감쇠 오디오 소스 설정 (가까이 올수록 괴물 발소리가 크게 들림)
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1.0f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.minDistance = 1.5f;
        audioSource.maxDistance = 16.0f;

        currentCell = mazeGenerator.WorldToGrid(transform.position);
        prevCell = currentCell;
        targetWorldPos = transform.position;
        hasTarget = false;
        PlayAnimation("Walk");
    }

    void Update()
    {
        if (mazeGenerator == null || playerTransform == null || playerController == null) return;
        if (playerController.IsGameEnded()) return;					// 클리어 또는 게임오버 시 즉시 정지

        UpdateMonsterPerception();									// 시야 + 손전등 빛 판정으로 상태 전환
        UpdateMonsterAnimation();									// 현재 상태에 맞는 애니메이션 재생
        MoveMonster();												// 현재 상태에 맞춰 미로 내 이동
    }

    /// <summary>
    /// 상태(배회/습격/도망)에 따라 Walk, Run, Get hit 애니메이션 전환
    /// </summary>
    void UpdateMonsterAnimation()
    {
        if (animator == null) return;

        if (currentState == MonsterState.Patrol)
        {
            fleeHitTimer = 0f;
            PlayAnimation("Walk", 0.15f, 1.0f);
        }
        else if (currentState == MonsterState.Chase)
        {
            fleeHitTimer = 0f;
            PlayAnimation("Run", 0.15f, 1.0f);
        }
        else // Flee: 처음 빛을 보면 0.7초간 천천히 움찔(Get hit) 후 Run으로 도망
        {
            if (fleeHitTimer <= 0f && currentAnimName != "Run")
            {
                fleeHitTimer = 0.7f;
                PlayAnimation("Get hit", 0.08f, 0.55f);			// 재생 속도 0.55배로 0.7초간 묵직하게 움찔
            }
            else if (fleeHitTimer > 0f)
            {
                fleeHitTimer -= Time.deltaTime;
                if (fleeHitTimer <= 0f)
                {
                    PlayAnimation("Run", 0.15f, 1.0f);
                }
            }
        }
    }

    void PlayAnimation(string stateName, float fadeTime = 0.15f, float animSpeed = 1.0f)
    {
        if (animator == null) return;
        animator.speed = animSpeed;
        if (currentAnimName == stateName) return;
        currentAnimName = stateName;
        animator.CrossFade(stateName, fadeTime);
    }

    /// <summary>
    /// 벡터 내적(Dot)과 Raycast로 괴물 시야 및 손전등 빛 판정
    /// </summary>
    void UpdateMonsterPerception()
    {
        Vector3 eyePos = transform.position + Vector3.up * 0.5f;
        Vector3 playerEyePos = playerTransform.position + Vector3.up * 0.5f;
        Vector3 toPlayer = playerEyePos - eyePos;
        float distToPlayer = toPlayer.magnitude;

        bool canSeePlayer = false;

        // 1. 괴물 시야 거리 및 시야각 내적 판정
        if (distToPlayer <= monsterSightRange)
        {
            Vector3 dirToPlayer = toPlayer.normalized;
            float dotMonster = Vector3.Dot(transform.forward, dirToPlayer);
            dotMonster = Mathf.Clamp(dotMonster, -1f, 1f);
            float monsterAngle = Mathf.Acos(dotMonster) * Mathf.Rad2Deg;

            // 시야각 이내이거나, 바로 등 뒤 초근접(1.8m 이내)이면 인지
            if ((dotMonster > 0 && monsterAngle < monsterSightAngle) || distToPlayer < 1.8f)
            {
                // 벽에 가려지지 않았는지 Raycast로 직선 시야 확인
                if (HasClearLineOfSight(eyePos, playerEyePos))
                {
                    canSeePlayer = true;
                }
            }
        }

        if (canSeePlayer)
        {
            lastSeenTimer = 0f;

            // 2. 플레이어가 괴물을 향해 손전등을 비추고 있는지 내적 판정
            bool isShiningLightAtMonster = IsPlayerShiningFlashlightAtMe(eyePos, playerEyePos, distToPlayer);

            if (isShiningLightAtMonster)
            {
                if (currentState != MonsterState.Flee)
                {
                    currentState = MonsterState.Flee;				// 빛 ON + 정면 주시 -> 즉시 도망!
                    hasTarget = false;								// 기존 플레이어 방향 이동 목표 취소
                }
            }
            else
            {
                currentState = MonsterState.Chase;					// 빛 OFF 또는 괴물을 등짐 -> 습격!
            }
        }
        else
        {
            // 시야에서 놓치면 일정 시간 추적/도망 유지 후 배회(Patrol)로 복귀
            if (currentState != MonsterState.Patrol)
            {
                lastSeenTimer += Time.deltaTime;
                if (lastSeenTimer >= loseSightTime)
                {
                    currentState = MonsterState.Patrol;
                    hasTarget = false;
                }
            }
        }
    }

    /// <summary>
    /// 플레이어 손전등이 켜져 있고, 괴물을 정면으로 비추는지 내적으로 판정
    /// </summary>
    bool IsPlayerShiningFlashlightAtMe(Vector3 monsterEye, Vector3 playerEye, float dist)
    {
        if (!playerController.IsFlashlightOn()) return false;		// 손전등 꺼져 있으면 false (습격 대상)
        if (dist > playerController.flashlightRange) return false;	// 사거리 밖이면 false

        Vector3 lightForward = (playerController.playerCamera != null)
            ? playerController.playerCamera.forward
            : playerTransform.forward;

        Vector3 dirToMonster = (monsterEye - playerEye).normalized;
        float dotProduct = Vector3.Dot(lightForward, dirToMonster);	// 내적으로 손전등 정면 각도 계산
        dotProduct = Mathf.Clamp(dotProduct, -1f, 1f);
        float angle = Mathf.Acos(dotProduct) * Mathf.Rad2Deg;

        return (dotProduct > 0 && angle < flashlightReactAngle);	// 빛 각도 안이면 true (도망!)
    }

    /// <summary>
    /// 두 지점 사이에 미로 벽이 가로막고 있지 않은지 Raycast로 확인
    /// </summary>
    bool HasClearLineOfSight(Vector3 fromPos, Vector3 toPos)
    {
        Vector3 dir = toPos - fromPos;
        float dist = dir.magnitude;
        if (dist <= 0.05f) return true;

        if (Physics.Raycast(fromPos, dir.normalized, out RaycastHit hit, dist))
        {
            // 첫 충돌 대상이 플레이어나 괴물 자신이 아니면 벽에 가려진 것
            if (hit.transform != playerTransform && !hit.transform.IsChildOf(playerTransform) && hit.transform != transform)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 상태별(배회/습격/도망) 미로 칸 기반 이동 처리
    /// </summary>
    void MoveMonster()
    {
        float speed = patrolSpeed;
        if (currentState == MonsterState.Chase) speed = chaseSpeed;
        else if (currentState == MonsterState.Flee)
        {
            speed = fleeSpeed;

            // 빛을 맞아 움찔(Get hit)하는 0.7초 동안은 보고 있던 그 방향 그대로 멈춰서 움찔함
            if (fleeHitTimer > 0f)
            {
                return;
            }
        }

        // 1. 습격(Chase) 상태이고 벽 없이 직선 시야가 트여있으면 플레이어에게 바로 돌진
        if (currentState == MonsterState.Chase)
        {
            Vector3 eyePos = transform.position + Vector3.up * 0.5f;
            Vector3 playerEyePos = playerTransform.position + Vector3.up * 0.5f;
            if (HasClearLineOfSight(eyePos, playerEyePos))
            {
                Vector3 directTarget = new Vector3(playerTransform.position.x, transform.position.y, playerTransform.position.z);
                MoveTowardPoint(directTarget, speed);
                return;
            }
        }

        // 2. 미로 칸 단위로 벽을 피해 다음 이동 목표 결정
        if (!hasTarget || Vector3.Distance(transform.position, targetWorldPos) < 0.25f)
        {
            currentCell = mazeGenerator.WorldToGrid(transform.position);
            Vector2Int nextCell = PickNextCell(currentCell);
            prevCell = currentCell;

            Vector3 cellCenter = mazeGenerator.GetCellCenterWorld(nextCell.x, nextCell.y);
            targetWorldPos = new Vector3(cellCenter.x, transform.position.y, cellCenter.z);
            hasTarget = true;
        }

        MoveTowardPoint(targetWorldPos, speed);
    }

    void MoveTowardPoint(Vector3 destination, float speed)
    {
        Vector3 moveDir = destination - transform.position;
        moveDir.y = 0f;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 8f);

            // 애니메이션(Walk/Run) 한 걸음 주기에 딱 맞춰 1회씩 발소리 재생
            if (animator != null && (currentAnimName == "Walk" || currentAnimName == "Run"))
            {
                AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                int currentStepHalf = Mathf.FloorToInt((stateInfo.normalizedTime % 1.0f) * 2f);
                if (currentStepHalf != lastStepHalf)
                {
                    lastStepHalf = currentStepHalf;
                    PlayMonsterFootstep();
                }
            }
            else
            {
                monsterStepTimer -= Time.deltaTime;
                if (monsterStepTimer <= 0f)
                {
                    PlayMonsterFootstep();
                    monsterStepTimer = (currentState == MonsterState.Patrol) ? 0.55f : 0.34f;
                }
            }
        }

        transform.position = Vector3.MoveTowards(transform.position, destination, speed * Time.deltaTime);
    }

    void PlayMonsterFootstep()
    {
        if (audioSource == null || monsterFootstepClip == null) return;
        audioSource.Stop();
        audioSource.clip = monsterFootstepClip;
        audioSource.volume = 0.75f;									// 확정된 괴물 발소리 볼륨 고정
        audioSource.pitch = Random.Range(0.92f, 1.08f);
        audioSource.Play();
    }

    /// <summary>
    /// 현재 상태에 맞춰 벽이 뚫린 인접 칸 중 최적의 다음 칸 선택
    /// </summary>
    Vector2Int PickNextCell(Vector2Int cell)
    {
        List<Vector2Int> neighbors = mazeGenerator.GetWalkableNeighbors(cell.x, cell.y);
        if (neighbors.Count == 0) return cell;

        if (currentState == MonsterState.Patrol)
        {
            // 막다른 길이 아니면 직전 칸(U턴) 제외하고 무작위 선택
            List<Vector2Int> forwardOptions = new List<Vector2Int>();
            foreach (Vector2Int n in neighbors)
            {
                if (n != prevCell) forwardOptions.Add(n);
            }
            if (forwardOptions.Count > 0)
            {
                return forwardOptions[Random.Range(0, forwardOptions.Count)];
            }
            return neighbors[0];
        }
        else if (currentState == MonsterState.Chase)
        {
            // 플레이어와 가장 가까워지는 칸 선택
            Vector2Int best = neighbors[0];
            float minDist = float.MaxValue;
            foreach (Vector2Int n in neighbors)
            {
                float d = Vector3.Distance(mazeGenerator.GetCellCenterWorld(n.x, n.y), playerTransform.position);
                if (d < minDist)
                {
                    minDist = d;
                    best = n;
                }
            }
            return best;
        }
        else // Flee: 플레이어 반대 방향이면서 가장 멀어지는 칸으로 도망 (막다른 길이면 제자리 유지)
        {
            Vector2Int best = cell;
            float maxDist = Vector3.Distance(transform.position, playerTransform.position);
            Vector3 toPlayer = playerTransform.position - transform.position;
            toPlayer.y = 0f;
            Vector3 toPlayerDir = (toPlayer.sqrMagnitude > 0.001f) ? toPlayer.normalized : Vector3.forward;

            foreach (Vector2Int n in neighbors)
            {
                Vector3 nPos = mazeGenerator.GetCellCenterWorld(n.x, n.y);
                Vector3 toNeighbor = nPos - transform.position;
                toNeighbor.y = 0f;

                // 플레이어 쪽으로 향하는 칸은 도망 경로에서 제외 (스쳐서 Game Over 방지)
                if (toNeighbor.sqrMagnitude > 0.001f && Vector3.Dot(toNeighbor.normalized, toPlayerDir) > 0.35f)
                {
                    continue;
                }

                float d = Vector3.Distance(nPos, playerTransform.position);
                if (d > maxDist)
                {
                    maxDist = d;
                    best = n;
                }
            }
            return best;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        // 플레이어와 접촉 시 공격 모션 + 공격 효과음 재생 후 게임 오버
        if (other.GetComponent<FirstPersonController>() != null)
        {
            PlayAnimation("Attack(1)", 0.05f);
            if (audioSource != null && monsterAttackClip != null)
            {
                audioSource.PlayOneShot(monsterAttackClip, 0.7f);	// 확정된 괴물 공격음 볼륨 고정
            }
            playerController.TriggerGameOver();
        }
    }
}
