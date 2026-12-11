using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("1. 이동 설정")]
    public float walkSpeed = 3.5f;									// 걷기 속도
    public float sprintSpeed = 6.0f;								// Shift 달리기 속도
    public float gravity = -9.81f;									// 중력 가속도

    [Header("2. 시점 회전")]
    public float mouseSensitivity = 2.0f;							// 마우스 회전 감도
    public float verticalLookLimit = 80f;							// 상하 시선 제한 각도

    [Header("3. 손전등 설정")]
    public Transform playerCamera;									// 1인칭 시점 메인 카메라
    public Light flashlight;										// 손전등 Spot Light
    public float flashlightSpotAngle = 65f;							// 손전등 비추는 각도
    public float flashlightRange = 30f;								// 손전등 사거리
    public float flashlightIntensity = 8f;							// 손전등 기본 밝기

    [Header("4. 화면 UI")]
    public Image vignetteImage;										// 비네트 UI 이미지
    public Image blackoutImage;										// 암전 UI 이미지
    [Range(0f, 0.95f)]
    public float blackoutDarkness = 0.35f;							// 암전 농도 수치
    public Color nightAmbientColor = new Color(0.18f, 0.20f, 0.24f);// 야간 배경광 색상

    [Header("5. 배터리 및 자원 관리")]
    public Slider batterySlider;									// 배터리 잔량 표시 슬라이더
    public Text batteryCountText;									// 보유 건전지 개수 텍스트
    public float maxBattery = 100f;									// 배터리 최대 용량
    public float currentBattery = 100f;								// 현재 배터리 잔량
    public float batteryDrainSpeed = 2.0f;							// 초당 배터리 소모량 (기본 2 = 50초 지속)
    public int spareBatteries = 0;									// 시작 시 기본 지급 여비 건전지 수 (0개 시작)
    public bool enableFlickerWarning = true;						// 20% 이하일 때 깜빡임 경고 연출 여부

    [Header("6. 열쇠 및 탈출 상호작용")]
    public MazeGenerator mazeGenerator;								// 미로 생성기 참조
    public int keysCollected = 0;									// 획득한 열쇠 개수
    public Text keyCountText;										// 보유 열쇠 UI 텍스트
    public Text lockCountText;										// 남은 자물쇠 수 UI 텍스트
    public Text interactionPromptText;								// 상호작용 안내 문구 (예: [E] 자물쇠 해제)
    public Text stageClearText;										// 스테이지 클리어 문구 UI
    public float interactionDistance = 2.5f;						// 상호작용 가능 거리 (2.5m)
    public bool showLabelPrefix = true;								// true: "열쇠: 0", false: "0" 숫자만 단독 표기
    private bool isStageCleared = false;							// 스테이지 클리어 완료 여부

    [Header("7. 스테이지 및 점수 정산 팝업창 (2단 정렬)")]
    public GameObject stageClearPanel;								// 클리어 결과창 패널
    public Text clearTitleText;										// 타이틀 텍스트 (STAGE 1 CLEAR!)
    public Text clearLabelsText;									// 왼쪽 한글 라벨 텍스트 (Bold, 좌측 정렬)
    public Text clearValuesText;									// 오른쪽 수치/점수 텍스트 (우측 정렬)
    public Button nextStageButton;									// 다음 스테이지 버튼 (0.3초 후 등장)
    public Text nextStageButtonText;								// 버튼 글자 (다음 스테이지 이동)
    public int totalCumulativeScore = 0;							// 전체 누적 점수
    private float stageStartTime = 0f;								// 스테이지 시작 시각
    private int stageKeysAcquired = 0;								// 이번 스테이지에서 획득한 총 열쇠 수 (게임오버 보너스 계산용)
    private Color clearTitleDefaultColor = Color.black;				// 클리어 창 기본 타이틀 색상 (검정)
    private bool isGameOver = false;								// 게임 오버 상태 여부
    public MainMenuController mainMenuController;					// 메인 메뉴 컨트롤러 참조

    [Header("8. 사운드 효과")]
    public AudioClip bgmClip;										// 배경음 (background music)
    public AudioClip footstepClip;									// 캐릭터 발소리 (character footstep)
    public AudioClip flashlightClip;								// 손전등 딸깍 (flashlight clicking)
    public AudioClip batteryChangeClip;								// 배터리 교체 (battery change)
    public AudioClip keyPickupClip;									// 열쇠 줍기 (key pickup)
    public AudioClip batteryPickupClip;								// 건전지 줍기 (battery pickup)
    public AudioClip padlockUnlockClip;								// 자물쇠 해제 (padlock unlock)
    public AudioClip doorOpenClip;									// 문 열림 (door open)
    public AudioClip stageClearClip;								// 스테이지 클리어 (stage clear)
    public AudioClip gameOverClip;									// 게임 오버 (game over)

    private AudioSource sfxSource;									// 효과음 재생용 AudioSource
    private AudioSource bgmSource;									// 배경음 루프 재생용 AudioSource
    private AudioSource footstepSource;								// 발소리 전용 AudioSource (겹침 방지)
    private AudioSource doorSource;									// 문 열림 배속 재생 전용 AudioSource
    private float footstepTimer = 0f;								// 발소리 간격 타이머

    private CharacterController characterController;				// 캐릭터 컨트롤러 컴포넌트
    private float cameraVerticalRotation = 0f;						// 카메라 상하 회전 누적값
    private Vector3 velocity;										// 현재 낙하 속도 벡터

    void Start()
    {
        characterController = GetComponent<CharacterController>();	// CharacterController 가져오기

        if (playerCamera == null && Camera.main != null)			// 카메라 비어있으면 메인 카메라 연결
            playerCamera = Camera.main.transform;

        if (flashlight == null)										// 손전등 비어있으면 자식에서 찾기
            flashlight = GetComponentInChildren<Light>();

        if (flashlight != null)										// 손전등 기본 수치 세팅
        {
            flashlight.spotAngle = flashlightSpotAngle;				// 각도 설정
            flashlight.innerSpotAngle = flashlightSpotAngle * 0.65f;// 내부 각도 설정
            flashlight.range = flashlightRange;						// 도달 거리 설정
            flashlight.intensity = flashlightIntensity;				// 밝기 설정
        }

        if (mazeGenerator == null)									// 미로 생성기 미연결 시 자동 탐색
            mazeGenerator = FindFirstObjectByType<MazeGenerator>();

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;	// 단색 환경광 모드
        RenderSettings.ambientLight = nightAmbientColor;			// 어두운 야간 배경색 지정
        RenderSettings.ambientIntensity = 1f;						// 배경광 세기 지정

        currentBattery = maxBattery;								// 시작 시 배터리 100% 충전
        bool isLightOn = (flashlight != null && flashlight.enabled);// 시작 시 손전등 상태 확인
        UpdateBlackoutUI(isLightOn);								// 초기 암전 UI 반영
        UpdateBatteryUI();											// 초기 배터리 UI 갱신
        UpdateKeyUI();												// 초기 열쇠 UI 갱신
        UpdateLockUI();												// 초기 자물쇠 UI 갱신

        stageStartTime = Time.time;									// 스테이지 시작 시각 기록
        if (clearTitleText != null)									// 기본 타이틀 색상 기억 (클리어 검정 / 게임오버 빨강 전환용)
            clearTitleDefaultColor = clearTitleText.color;
        if (stageClearPanel != null)								// 시작 시 결과창 숨김
            stageClearPanel.SetActive(false);

        if (nextStageButton != null)								// 다음 스테이지 버튼 클릭 이벤트 등록
            nextStageButton.onClick.AddListener(OnNextStageButtonClicked);

        if (mainMenuController == null)
            mainMenuController = FindFirstObjectByType<MainMenuController>();

        if (mainMenuController == null)
        {
            Cursor.lockState = CursorLockMode.Locked;				// 메인 메뉴가 없을 때만 즉시 커서 고정
            Cursor.visible = false;
        }

        // 사운드 오디오 소스 세팅
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        footstepSource = gameObject.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;
        footstepSource.spatialBlend = 0f;
        footstepSource.clip = footstepClip;

        doorSource = gameObject.AddComponent<AudioSource>();
        doorSource.playOnAwake = false;
        doorSource.spatialBlend = 0f;

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
        bgmSource.spatialBlend = 0f;
        bgmSource.volume = 0.5f;									// 확정된 BGM 볼륨 고정
        if (bgmClip != null)
        {
            bgmSource.clip = bgmClip;
            bgmSource.Play();
        }
    }

    /// <summary>
    /// 메인 화면에서 [게임 시작] 클릭 시 호출 (시간 재개 및 커서 고정)
    /// </summary>
    public void StartGameFromMenu()
    {
        Time.timeScale = 1f;
        isStageCleared = false;
        isGameOver = false;
        stageStartTime = Time.time;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (Time.timeScale == 0f || isStageCleared || isGameOver) return;	// 메인 메뉴 대기, 클리어 또는 게임오버 시 즉시 정지

        HandleMouseLook();											// 마우스 시점 회전 처리
        HandleMovement();											// 키보드 이동 처리
        HandleFlashlightToggle();									// 손전등 ON/OFF 토글 처리
        HandleBattery();											// 배터리 실시간 소모 및 방전 처리
        HandleReload();												// R키 건전지 교체 처리
        HandleDoorInteraction();									// 출구 문 상호작용 및 탈출 처리
        HandleCursorLock();											// ESC 커서 토글 처리
    }

    /// 마우스 시점 회전
    void HandleMouseLook()
    {
        if (Mouse.current == null) return;							// 마우스 장치 확인

        Vector2 mouseDelta = Mouse.current.delta.ReadValue() * 0.1f;	// 마우스 이동 델타값 읽기
        float mouseX = mouseDelta.x * mouseSensitivity;				// 감도 적용 좌우 회전값 계산
        float mouseY = mouseDelta.y * mouseSensitivity;				// 감도 적용 상하 회전값 계산

        transform.Rotate(Vector3.up * mouseX);						// Y축 기준 플레이어 좌우 회전

        if (playerCamera != null)
        {
            cameraVerticalRotation -= mouseY;						// 마우스 Y 입력에 따라 각도 누적
            cameraVerticalRotation = Mathf.Clamp(cameraVerticalRotation, -verticalLookLimit, verticalLookLimit);	// 상하 각도 제한
            playerCamera.localRotation = Quaternion.Euler(cameraVerticalRotation, 0f, 0f);	// 카메라에 상하 각도 적용
        }
    }

    /// WASD 이동 및 중력
    void HandleMovement()
    {
        if (Keyboard.current == null) return;						// 키보드 장치 확인

        float moveX = 0f;											// 좌우 이동값 (-1 ~ 1)
        float moveZ = 0f;											// 전후 이동값 (-1 ~ 1)

        if (Keyboard.current.wKey.isPressed) moveZ += 1f;			// W키 전진
        if (Keyboard.current.sKey.isPressed) moveZ -= 1f;			// S키 후진
        if (Keyboard.current.aKey.isPressed) moveX -= 1f;			// A키 좌측
        if (Keyboard.current.dKey.isPressed) moveX += 1f;			// D키 우측

        bool isSprinting = Keyboard.current.leftShiftKey.isPressed;	// Left Shift 달리기 여부
        float currentSpeed = isSprinting ? sprintSpeed : walkSpeed;	// 달리기 여부에 따라 속도 결정

        Vector3 moveDirection = (transform.right * moveX + transform.forward * moveZ).normalized;	// 이동 방향 벡터 정규화
        characterController.Move(moveDirection * currentSpeed * Time.deltaTime);	// 캐릭터 이동 실행

        // 이동 중 발소리 재생 (평지 미로이므로 isGrounded 깜빡임 없이 일정한 박자 유지)
        if (moveDirection.sqrMagnitude > 0.01f)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                if (footstepSource != null && footstepClip != null)
                {
                    footstepSource.clip = footstepClip;
                    footstepSource.volume = 0.4f;
                    footstepSource.pitch = Random.Range(0.95f, 1.05f);
                    footstepSource.Play();
                }
                footstepTimer = isSprinting ? 0.45f : 0.68f;
            }
        }
        else
        {
            footstepTimer = 0.05f;
        }

        if (characterController.isGrounded && velocity.y < 0)		// 지면에 닿아있는 상태 판정
        {
            velocity.y = -2f;										// 바닥에 안정적으로 밀착
        }
        else
        {
            velocity.y += gravity * Time.deltaTime;					// 공중에 있을 때 중력 가속도 누적
        }

        characterController.Move(velocity * Time.deltaTime);		// 중력 낙하 이동 실행
    }

    /// 손전등 ON/OFF 토글
    void HandleFlashlightToggle()
    {
        if (Keyboard.current == null) return;						// 키보드 장치 확인

        if (Keyboard.current.fKey.wasPressedThisFrame && flashlight != null)
        {
            // 배터리가 방전되었을 때는 켜지지 않음
            if (!flashlight.enabled && currentBattery <= 0f)
            {
                Debug.Log("건전지가 방전되어 불을 켤 수 없습니다. (R키로 교체 필요)");
                return;
            }

            flashlight.enabled = !flashlight.enabled;				// 손전등 상태 반전
            UpdateBlackoutUI(flashlight.enabled);					// 화면 암전 상태 갱신
            PlaySFX(flashlightClip, 1.5f);							// 손전등 딸깍 효과음 (1.5배 증폭)
            Debug.Log(flashlight.enabled ? "손전등 ON" : "손전등 OFF");
        }
    }

    /// 배터리 실시간 소모 및 방전
    void HandleBattery()
    {
        if (flashlight != null && flashlight.enabled)
        {
            currentBattery -= batteryDrainSpeed * Time.deltaTime;	// 불 켜져 있을 때만 배터리 소모

            // 20% 이하일 때 깜빡임(Flicker) 경고 연출
            if (enableFlickerWarning && currentBattery <= (maxBattery * 0.2f) && currentBattery > 0f)
            {
                if (Random.value < 0.12f)							// 12% 확률로 불빛 미세 깜빡임
                    flashlight.intensity = flashlightIntensity * Random.Range(0.2f, 0.6f);
                else
                    flashlight.intensity = flashlightIntensity;
            }
            else
            {
                flashlight.intensity = flashlightIntensity;
            }

            // 배터리가 완전히 다 닳았을 때 (방전)
            if (currentBattery <= 0f)
            {
                currentBattery = 0f;
                flashlight.enabled = false;							// 불빛 강제 소등
                UpdateBlackoutUI(false);							// 화면 암전 전환
                Debug.Log("배터리가 완전히 방전되었습니다!");
            }

            UpdateBatteryUI();										// 게이지 바 갱신
        }
    }

    /// R키를 눌러 새 건전지로 교체
    void HandleReload()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            // 여비 건전지가 1개 이상 있고, 배터리가 100% 미만일 때만 교체
            if (spareBatteries > 0 && currentBattery < maxBattery)
            {
                spareBatteries--;									// 여비 건전지 1개 소모
                currentBattery = maxBattery;						// 100% 풀충전
                UpdateBatteryUI();									// UI 즉시 반영
                PlaySFX(batteryChangeClip, 0.3f);					// 건전지 교체 효과음
                Debug.Log($"건전지 교체 완료! (남은 여비 건전지: {spareBatteries}개)");
            }
            else if (spareBatteries <= 0)
            {
                Debug.Log("교체할 여비 건전지가 없습니다!");
            }
        }
    }

    /// <summary>
    /// 열쇠 아이템 획득
    /// </summary>
    public void AddKey()
    {
        keysCollected++;											// 열쇠 보유량 1 증가
        stageKeysAcquired++;										// 이번 스테이지 누적 획득 열쇠 수 증가
        UpdateKeyUI();												// UI 갱신
        PlaySFX(keyPickupClip, 0.8f);								// 열쇠 줍기 효과음
        Debug.Log($"열쇠를 획득했습니다! (현재 보유: {keysCollected}개)");
    }

    /// <summary>
    /// 여비 건전지 아이템 획득
    /// </summary>
    public void AddBattery()
    {
        spareBatteries++;											// 여비 건전지 1개 추가
        UpdateBatteryUI();											// UI 갱신
        PlaySFX(batteryPickupClip, 0.7f);							// 건전지 줍기 효과음
        Debug.Log($"여비 건전지를 획득했습니다! (현재 보유: {spareBatteries}개)");
    }

    /// <summary>
    /// 열쇠 보유량 UI 표시 갱신
    /// </summary>
    void UpdateKeyUI()
    {
        if (keyCountText != null)
        {
            keyCountText.text = showLabelPrefix ? $"열쇠: {keysCollected}" : $"{keysCollected}";
        }
    }

    /// <summary>
    /// 남은 자물쇠 개수 UI 표시 갱신
    /// </summary>
    public void UpdateLockUI()
    {
        if (lockCountText != null)
        {
            int totalLocks = (mazeGenerator != null) ? mazeGenerator.padlocks.Count : 3;
            int unlocked = (mazeGenerator != null) ? mazeGenerator.unlockedPadlockCount : 0;
            int remainingLocks = Mathf.Max(0, totalLocks - unlocked);
            lockCountText.text = showLabelPrefix ? $"자물쇠: {remainingLocks}" : $"{remainingLocks}";
        }
    }

    /// <summary>
    /// 출구 문 자물쇠 해제 및 탈출 상호작용
    /// </summary>
    void HandleDoorInteraction()
    {
        if (mazeGenerator == null || isStageCleared) return;		// 미로 정보가 없거나 이미 탈출했으면 종료

        // 출구 문 위치와의 거리 계산
        Vector3 doorPos = (mazeGenerator.exitDoorObject != null)
            ? mazeGenerator.exitDoorObject.transform.position
            : Vector3.zero;

        float distToDoor = Vector3.Distance(transform.position, doorPos);	// 플레이어와 문 사이 거리

        // 1. 문이 아직 잠겨있을 때 (자물쇠가 남아있는 상태)
        if (!mazeGenerator.isDoorOpen)
        {
            if (distToDoor <= interactionDistance)					// 상호작용 범위(2.5m) 안에 들어옴
            {
                if (interactionPromptText != null)
                {
                    if (keysCollected > 0)
                    {
                        interactionPromptText.text = "[E] 키를 눌러 자물쇠 해제";
                    }
                    else
                    {
                        interactionPromptText.text = "자물쇠를 풀려면 열쇠가 필요합니다.";
                    }
                    interactionPromptText.gameObject.SetActive(true);	// 안내 문구 표시
                }

                // E키를 눌러 자물쇠 해제 시도
                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    if (keysCollected > 0)
                    {
                        keysCollected--;							// 보유 열쇠 1개 소모
                        UpdateKeyUI();								// 열쇠 UI 즉시 반영
                        mazeGenerator.UnlockOnePadlock();			// 자물쇠 1개 해제 실행
                        UpdateLockUI();								// 남은 자물쇠 UI 즉시 반영 (3 -> 2 -> 1 -> 0)
                        PlaySFX(padlockUnlockClip, 0.3f);
                        if (mazeGenerator.isDoorOpen && doorSource != null && doorOpenClip != null)
                        {
                            doorSource.clip = doorOpenClip;
                            doorSource.volume = 0.3f;
                            doorSource.pitch = Mathf.Max(1f, doorOpenClip.length / 5.0f);	// 5초에 맞춰 자동 배속 재생
                            doorSource.Play();
                        }
                    }
                }
            }
            else
            {
                // 범위 밖으로 나가면 안내 문구 숨김
                if (interactionPromptText != null && interactionPromptText.gameObject.activeSelf)
                {
                    interactionPromptText.gameObject.SetActive(false);
                }
            }
        }
        else
        {
            // 2. 3개 자물쇠를 모두 풀어 문이 열렸을 때
            if (interactionPromptText != null && interactionPromptText.gameObject.activeSelf)
            {
                interactionPromptText.gameObject.SetActive(false);	// 자물쇠 안내 문구 닫기
            }

            // 열린 문턱을 넘어 환한 탈출광 속으로 진입 시 스테이지 클리어
            if (transform.position.z > doorPos.z + 0.3f)
            {
                TriggerStageClear();
            }
        }
    }

    /// <summary>
    /// 스테이지 클리어 처리 및 점수 정산
    /// </summary>
    void TriggerStageClear()
    {
        if (isStageCleared) return;
        isStageCleared = true;
        PlaySFX(stageClearClip, 0.8f);								// 스테이지 클리어 효과음

        float clearTime = Time.time - stageStartTime;				// 탈출 소요 시간 계산
        int minutes = Mathf.FloorToInt(clearTime / 60f);
        int seconds = Mathf.FloorToInt(clearTime % 60f);
        string timeStr = $"{minutes:D2}:{seconds:D2}";

        // 1. 시간 보너스 (배터리 보너스보다 훨씬 큼! 빠른 탈출 최우선 유도)
        // 최대 3000점에서 1초당 10점 감점 (최소 0점)
        int timeBonus = Mathf.Max(0, 3000 - Mathf.FloorToInt(clearTime * 10f));

        // 2. 배터리 보너스 (남은 배터리% + 소지 건전지당 50점 -> 파밍 어뷰징 방지)
        int batteryBonus = Mathf.FloorToInt(currentBattery * 0.5f) + (spareBatteries * 50);

        // 3. 스테이지 기본 클리어 점수 (1000점) + 보너스 합산
        int baseClearScore = 1000;
        int stageScore = baseClearScore + timeBonus + batteryBonus;
        totalCumulativeScore += stageScore;

        // 마우스 커서 해제 (결과창 버튼 클릭 가능하도록)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 게임 세계 시간 일시정지 (배경 화면 및 월드 완전 정지)
        Time.timeScale = 0f;

        // 0.3초 간격 순차 노출 코루틴 실행 (현실 시간 기준 Realtime)
        StartCoroutine(ShowClearResultRoutine(timeStr, timeBonus, batteryBonus, stageScore));

        Debug.Log($"🎉 STAGE CLEAR! 소요시간: {timeStr}, 시간보너스: {timeBonus}, 배터리보너스: {batteryBonus}, 스테이지점수: {stageScore}, 누적총점: {totalCumulativeScore}");
    }

    /// <summary>
    /// 0.3초 간격으로 한 줄씩 순차적으로 글자가 뜨는 결과창 연출 (2단 컬럼 정렬)
    /// </summary>
    IEnumerator ShowClearResultRoutine(string timeStr, int timeBonus, int batteryBonus, int stageScore)
    {
        if (stageClearPanel == null) yield break;

        // 0. 시작 전: 텍스트 내용 비우기 및 버튼 숨기기
        if (clearLabelsText != null) clearLabelsText.text = "";
        if (clearValuesText != null) clearValuesText.text = "";
        if (nextStageButton != null) nextStageButton.gameObject.SetActive(false);

        // 1. 팝업창 활성화 및 타이틀 '즉시' 표시
        stageClearPanel.SetActive(true);
        int currentStage = (mazeGenerator != null) ? mazeGenerator.currentStage : 1;
        if (clearTitleText != null)
        {
            clearTitleText.color = clearTitleDefaultColor;			// 클리어 시 검정(기본) 글씨 복원
            if (currentStage >= 3)
                clearTitleText.text = "FINAL ESCAPE SUCCESS!";
            else
                clearTitleText.text = $"STAGE {currentStage} CLEAR!";
        }

        // 2. 0.3초 후: 소요 시간 표시 (Time.timeScale = 0 상태이므로 Realtime 사용)
        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text = "<b>소요 시간</b>";
        if (clearValuesText != null) clearValuesText.text = $"{timeStr}";

        // 3. 0.3초 후: 시간 보너스 표시
        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<b>시간 보너스</b>";
        if (clearValuesText != null) clearValuesText.text += $"\n+{timeBonus:N0}점";

        // 4. 0.3초 후: 배터리 보너스 표시
        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<b>배터리 보너스</b>";
        if (clearValuesText != null) clearValuesText.text += $"\n+{batteryBonus:N0}점";

        // 5. 0.3초 후: 스테이지 점수 표시
        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<b>스테이지 점수</b>";
        if (clearValuesText != null) clearValuesText.text += $"\n{stageScore:N0}점";

        // 6. 0.3초 후: 누적 총점 표시 (파란 글씨 강조)
        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<color=#1D4ED8><b>총 누적 점수</b></color>";
        if (clearValuesText != null) clearValuesText.text += $"\n<color=#1D4ED8><b>{totalCumulativeScore:N0}점</b></color>";

        // 7. 0.3초 후: 다음 스테이지 이동 버튼 표시
        yield return new WaitForSecondsRealtime(0.3f);
        if (nextStageButton != null)
        {
            if (nextStageButtonText != null)
            {
                if (currentStage >= 3)
                    nextStageButtonText.text = "메인으로";
                else
                    nextStageButtonText.text = $"다음 스테이지 (STAGE {currentStage + 1})";
            }
            nextStageButton.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// [다음 스테이지] 버튼 클릭 시 호출
    /// </summary>
    public void OnNextStageButtonClicked()
    {
        if (mazeGenerator == null) return;

        // 게임 세계 시간 정상 재개
        Time.timeScale = 1f;

        if (!isGameOver && mazeGenerator.currentStage < 3)
        {
            // 다음 스테이지로 진행 (16x16 -> 20x20 -> 24x24)
            int nextStage = mazeGenerator.currentStage + 1;

            if (stageClearPanel != null) stageClearPanel.SetActive(false);

            // 열쇠, 배터리 및 상태 초기화 (스테이지별 독립 파밍 및 정산)
            keysCollected = 0;
            stageKeysAcquired = 0;
            spareBatteries = 0;
            currentBattery = maxBattery;
            isStageCleared = false;
            stageStartTime = Time.time;

            // 마우스 커서 다시 고정
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // 다음 스테이지 미로 생성 및 플레이어 배치
            mazeGenerator.SetupStage(nextStage);

            // UI 갱신
            UpdateKeyUI();
            UpdateLockUI();
            UpdateBatteryUI();

            Debug.Log($"STAGE {nextStage} 시작! (미로 크기: {mazeGenerator.gridWidth}x{mazeGenerator.gridDepth})");
        }
        else
        {
            // 게임 오버 또는 3스테이지 최종 클리어 후 처음부터 다시 시작
            if (stageClearPanel != null) stageClearPanel.SetActive(false);

            totalCumulativeScore = 0;
            keysCollected = 0;
            stageKeysAcquired = 0;
            spareBatteries = 0;
            currentBattery = maxBattery;
            isStageCleared = false;
            isGameOver = false;
            stageStartTime = Time.time;

            if (flashlight != null) flashlight.enabled = true;
            UpdateBlackoutUI(true);

            mazeGenerator.SetupStage(1);

            UpdateKeyUI();
            UpdateLockUI();
            UpdateBatteryUI();

            if (mainMenuController != null)
            {
                mainMenuController.ShowMainMenu();					// 메인 화면으로 복귀
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Debug.Log("메인 화면으로 돌아갑니다. (STAGE 1 초기화 완료)");
        }
    }

    /// <summary>
    /// 현재 손전등이 켜져 있는지 반환 (MonsterAI 빛 판정용)
    /// </summary>
    public bool IsFlashlightOn()
    {
        return (flashlight != null && flashlight.enabled && currentBattery > 0f);
    }

    /// <summary>
    /// 스테이지 클리어 또는 게임오버 종료 상태 여부 반환
    /// </summary>
    public bool IsGameEnded()
    {
        return (isStageCleared || isGameOver);
    }

    /// <summary>
    /// 괴물에게 습격당했을 때 클리어 창(stageClearPanel)을 재활용해 게임 오버 정산 표시
    /// </summary>
    public void TriggerGameOver()
    {
        if (isStageCleared || isGameOver) return;

        isGameOver = true;
        PlaySFX(gameOverClip, 0.8f);								// 게임 오버 효과음
        Time.timeScale = 0f;										// 게임 세계 시간 정지

        Cursor.lockState = CursorLockMode.None;						// 마우스 커서 잠금 해제
        Cursor.visible = true;

        string timeStr = "-";										// 통과 실패 시 소요 시간은 '-' 표시

        int keyBonus = keysCollected * 100;							// 현재 보유 열쇠 1개 당 100점
        int unlockedLocks = (mazeGenerator != null) ? mazeGenerator.unlockedPadlockCount : 0;
        int lockBonus = unlockedLocks * 300;						// 자물쇠 1개 해제 당 300점
        int stageScore = keyBonus + lockBonus;
        totalCumulativeScore += stageScore;

        if (stageClearPanel != null)
        {
            StartCoroutine(ShowGameOverResultRoutine(timeStr, keyBonus, lockBonus, stageScore));
        }

        Debug.Log($"GAME OVER! 소요시간: {timeStr}, 열쇠보너스: {keyBonus}, 자물쇠보너스: {lockBonus}, 스테이지점수: {stageScore}, 누적총점: {totalCumulativeScore}");
    }

    /// <summary>
    /// 0.3초 간격으로 한 줄씩 순차적으로 뜨는 게임 오버 결과창 연출
    /// </summary>
    IEnumerator ShowGameOverResultRoutine(string timeStr, int keyBonus, int lockBonus, int stageScore)
    {
        if (stageClearPanel == null) yield break;

        if (clearLabelsText != null) clearLabelsText.text = "";
        if (clearValuesText != null) clearValuesText.text = "";
        if (nextStageButton != null) nextStageButton.gameObject.SetActive(false);

        stageClearPanel.SetActive(true);
        if (clearTitleText != null)
        {
            clearTitleText.color = new Color(0.85f, 0.1f, 0.1f);	// 게임오버 타이틀은 빨간 글씨
            clearTitleText.text = "GAME OVER!";
        }

        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text = "<b>소요 시간</b>";
        if (clearValuesText != null) clearValuesText.text = $"{timeStr}";

        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<b>열쇠 보너스</b>";
        if (clearValuesText != null) clearValuesText.text += $"\n+{keyBonus:N0}점";

        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<b>자물쇠 보너스</b>";
        if (clearValuesText != null) clearValuesText.text += $"\n+{lockBonus:N0}점";

        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<b>스테이지 점수</b>";
        if (clearValuesText != null) clearValuesText.text += $"\n{stageScore:N0}점";

        yield return new WaitForSecondsRealtime(0.3f);
        if (clearLabelsText != null) clearLabelsText.text += "\n<color=#1D4ED8><b>총 누적 점수</b></color>";
        if (clearValuesText != null) clearValuesText.text += $"\n<color=#1D4ED8><b>{totalCumulativeScore:N0}점</b></color>";

        yield return new WaitForSecondsRealtime(0.3f);
        if (nextStageButton != null)
        {
            if (nextStageButtonText != null)
            {
                nextStageButtonText.text = "메인으로";
            }
            nextStageButton.gameObject.SetActive(true);
        }
    }

    /// 배터리 슬라이더 및 개수 UI 갱신
    void UpdateBatteryUI()
    {
        if (batterySlider != null)
        {
            batterySlider.value = currentBattery / maxBattery;		// 0.0 ~ 1.0 비율로 슬라이더 반영

            // 0%일 때는 초록색 게이지(Fill)를 비활성화하여 회색 빈 바만 표시
            if (batterySlider.fillRect != null)
            {
                batterySlider.fillRect.gameObject.SetActive(currentBattery > 0.001f);
            }
        }

        if (batteryCountText != null)
        {
            batteryCountText.text = showLabelPrefix ? $"건전지: {spareBatteries}" : $"{spareBatteries}";
        }
    }

    /// 암전 UI 투명도 변경
    void UpdateBlackoutUI(bool isLightOn)
    {
        if (blackoutImage == null) return;							// 연결된 UI 이미지가 없으면 패스

        float alpha = isLightOn ? 0f : blackoutDarkness;			// 켜짐: 0 (투명), 꺼짐: 0.83 (어둠)
        blackoutImage.color = new Color(0f, 0f, 0f, alpha);			// 검은색 Image 알파값 대입
    }

    /// ESC 커서 잠금 해제
    void HandleCursorLock()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;					// ESC 누르면 마우스 커서 고정 해제
            Cursor.visible = true;									// 마우스 커서 화면에 표시
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.None)
        {
            Cursor.lockState = CursorLockMode.Locked;				// 마우스 좌클릭 시 게임 화면으로 커서 재고정
            Cursor.visible = false;									// 마우스 커서 숨기기
        }
    }

    void PlaySFX(AudioClip clip, float volume)
    {
        if (sfxSource != null && clip != null)
        {
            sfxSource.PlayOneShot(clip, volume);
        }
    }
}
