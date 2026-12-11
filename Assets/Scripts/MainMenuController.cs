using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

[Serializable]
public class TutorialPageData
{
    public string title;											// 기능 제목 (예: 이동 및 달리기)
    [TextArea(2, 4)]
    public string description;										// 기능 설명 글
    public VideoClip videoClip;										// 해당 기능 설명 영상 (.mp4)
}

public class MainMenuController : MonoBehaviour
{
    [Header("1. 메인 화면 UI 연결")]
    public GameObject mainMenuPanel;								// 메인 메뉴 패널
    public Image menuBlackoutImage;									// 깜빡임 연출용 검정 오버레이 (Blackout)
    public Button startButton;										// 게임 시작 버튼
    public Button howToPlayButton;									// 조작 방법 버튼

    [Header("2. 조작 방법 팝업 UI 연결")]
    public GameObject howToPlayPanel;								// 조작 방법 팝업 패널
    public Button closeButton;										// X 닫기 버튼
    public RawImage videoScreen;									// 영상이 출력될 RawImage
    public Text guideTitleText;										// 기능 제목 (Guide1)
    public Text guideDescText;										// 기능 설명 (Guide2)
    public Button prevButton;										// 이전 페이지 버튼 (◀)
    public Button nextButton;										// 다음 페이지 버튼 (▶)

    [Header("3. 조작 방법 페이지 (기본 5페이지)")]
    public TutorialPageData[] tutorialPages = new TutorialPageData[]
    {
        new TutorialPageData { title = "1. 이동 및 달리기", description = "W, A, S, D 키로 이동하고 Shift 키를 누르면 빠르게 달립니다.\n마우스를 움직여 주변 시야를 살필 수 있습니다." },
        new TutorialPageData { title = "2. 손전등 조작", description = "F 키를 눌러 손전등을 켜고 끌 수 있습니다.\n손전등이 켜져 있는 동안 배터리가 소모됩니다." },
        new TutorialPageData { title = "3. 건전지 수집 및 교체", description = "미로에 떨어진 건전지를 줍고, R 키를 눌러 배터리를 100% 충전합니다.\n배터리가 20% 이하로 떨어지면 불빛이 깜빡입니다." },
        new TutorialPageData { title = "4. 열쇠 수집 및 탈출", description = "열쇠 3개를 모아 출구 철문 앞에서 E 키를 눌러 자물쇠를 모두 해제하세요." },
        new TutorialPageData { title = "5. 그림자 괴물 대처법", description = "손전등 빛을 괴물에게 비추면 빛을 피해 도망칩니다.\n불을 끄거나 괴물을 등지면 습격당해 게임 오버가 됩니다!" }
    };

    [Header("4. 메인 화면 사운드")]
    public AudioClip monsterRoarClip;								// 일정 간격으로 울리는 괴물 울음소리
    [Range(0f, 1f)] public float monsterRoarVolume = 0.6f;

    [Header("5. 플레이어 참조")]
    public FirstPersonController playerController;					// 게임 시작/재개 연동

    private VideoPlayer videoPlayer;								// 조작법 영상 재생기
    private RenderTexture videoRenderTexture;						// RawImage 출력용 렌더 텍스처
    private AudioSource menuAudioSource;							// 괴물 울음소리 재생용 오디오 소스
    private int currentPage = 0;									// 현재 보고 있는 조작법 페이지 인덱스
    private bool isMenuActive = true;								// 현재 메인 메뉴 대기 중 여부

    void Awake()
    {
        if (playerController == null)
            playerController = FindFirstObjectByType<FirstPersonController>();

        menuAudioSource = gameObject.AddComponent<AudioSource>();
        menuAudioSource.playOnAwake = false;
        menuAudioSource.spatialBlend = 0f;

        SetupVideoPlayer();
    }

    void Start()
    {
        // 버튼 이벤트 연결
        if (startButton != null) startButton.onClick.AddListener(OnStartGameClicked);
        if (howToPlayButton != null) howToPlayButton.onClick.AddListener(OnOpenHowToPlay);
        if (closeButton != null) closeButton.onClick.AddListener(OnCloseHowToPlay);
        if (prevButton != null) prevButton.onClick.AddListener(OnPrevPage);
        if (nextButton != null) nextButton.onClick.AddListener(OnNextPage);

        ShowMainMenu();
    }

    /// <summary>
    /// RawImage에 .mp4 영상을 출력하기 위한 VideoPlayer 및 RenderTexture 세팅
    /// </summary>
    void SetupVideoPlayer()
    {
        videoPlayer = gameObject.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = true;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;	// 안내 영상은 무음 반복 재생
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;

        videoRenderTexture = new RenderTexture(1280, 720, 0);
        videoPlayer.targetTexture = videoRenderTexture;

        if (videoScreen != null)
        {
            videoScreen.texture = videoRenderTexture;
        }
    }

    /// <summary>
    /// 메인 화면 표시 및 게임 일시정지
    /// </summary>
    public void ShowMainMenu()
    {
        isMenuActive = true;
        Time.timeScale = 0f;

        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (howToPlayPanel != null) howToPlayPanel.SetActive(false);

        if (menuBlackoutImage != null)
        {
            menuBlackoutImage.color = new Color(0f, 0f, 0f, 0f);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        StopAllCoroutines();
        StartCoroutine(MenuFlashlightFlickerRoutine());
        StartCoroutine(MenuMonsterRoarRoutine());
    }

    /// <summary>
    /// 게임 시작 버튼 클릭 시 메인 화면을 닫고 본 게임 시작
    /// </summary>
    public void OnStartGameClicked()
    {
        isMenuActive = false;
        StopAllCoroutines();

        if (videoPlayer != null && videoPlayer.isPlaying) videoPlayer.Stop();
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (howToPlayPanel != null) howToPlayPanel.SetActive(false);

        if (playerController != null)
        {
            playerController.StartGameFromMenu();
        }
        else
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    /// <summary>
    /// 20~30초 간격으로 게임 내 저배터리 손전등과 동일한 깜빡임 연출
    /// </summary>
    IEnumerator MenuFlashlightFlickerRoutine()
    {
        while (isMenuActive)
        {
            float waitSec = UnityEngine.Random.Range(20f, 30f);
            yield return new WaitForSecondsRealtime(waitSec);

            if (!isMenuActive || menuBlackoutImage == null) yield break;

            // 배터리 20% 이하 깜빡임(12% 확률로 0.2~0.6 밝기 저하)과 동일한 느낌 재현
            float flickerDuration = UnityEngine.Random.Range(0.7f, 1.2f);
            float elapsed = 0f;
            while (elapsed < flickerDuration && isMenuActive)
            {
                float alpha = (UnityEngine.Random.value < 0.35f) ? UnityEngine.Random.Range(0.4f, 0.8f) : 0f;
                menuBlackoutImage.color = new Color(0f, 0f, 0f, alpha);
                yield return new WaitForSecondsRealtime(0.05f);
                elapsed += 0.05f;
            }

            menuBlackoutImage.color = new Color(0f, 0f, 0f, 0f);
        }
    }

    /// <summary>
    /// 약 1분(50~70초) 간격으로 메인 화면에서 괴물 울음소리 재생
    /// </summary>
    IEnumerator MenuMonsterRoarRoutine()
    {
        while (isMenuActive)
        {
            float waitSec = UnityEngine.Random.Range(50f, 70f);
            yield return new WaitForSecondsRealtime(waitSec);

            if (isMenuActive && menuAudioSource != null && monsterRoarClip != null)
            {
                menuAudioSource.PlayOneShot(monsterRoarClip, monsterRoarVolume);
            }
        }
    }

    void OnOpenHowToPlay()
    {
        if (howToPlayPanel != null) howToPlayPanel.SetActive(true);
        currentPage = 0;
        ShowPage(currentPage);
    }

    void OnCloseHowToPlay()
    {
        if (videoPlayer != null && videoPlayer.isPlaying) videoPlayer.Stop();
        if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
    }

    void OnPrevPage()
    {
        if (currentPage > 0)
        {
            currentPage--;
            ShowPage(currentPage);
        }
    }

    void OnNextPage()
    {
        if (tutorialPages != null && currentPage < tutorialPages.Length - 1)
        {
            currentPage++;
            ShowPage(currentPage);
        }
    }

    /// <summary>
    /// 현재 페이지에 맞게 영상, 제목, 설명 및 이전/다음 버튼 표시 갱신
    /// </summary>
    void ShowPage(int index)
    {
        if (tutorialPages == null || tutorialPages.Length == 0) return;
        index = Mathf.Clamp(index, 0, tutorialPages.Length - 1);

        TutorialPageData data = tutorialPages[index];

        if (guideTitleText != null) guideTitleText.text = data.title;
        if (guideDescText != null) guideDescText.text = data.description;

        // 1페이지에는 ◀ 숨김, 마지막 페이지에는 ▶ 숨김
        if (prevButton != null) prevButton.gameObject.SetActive(index > 0);
        if (nextButton != null) nextButton.gameObject.SetActive(index < tutorialPages.Length - 1);

        if (videoPlayer != null)
        {
            videoPlayer.Stop();
            if (data.videoClip != null)
            {
                videoPlayer.clip = data.videoClip;
                videoPlayer.Play();
            }
        }
    }
}
