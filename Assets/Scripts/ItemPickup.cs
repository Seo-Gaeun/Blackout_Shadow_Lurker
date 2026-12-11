using UnityEngine;

public enum ItemType
{
    Key,															// 열쇠 아이템
    Battery															// 건전지 아이템
}

public class ItemPickup : MonoBehaviour
{
    [Header("아이템 설정")]
    public ItemType itemType;										// 아이템 종류 (Key 또는 Battery)
    public float rotationSpeed = 60f;								// 제자리 회전 속도
    public float bobSpeed = 2f;										// 상하 둥실둥실 속도
    public float bobHeight = 0.08f;									// 상하 둥실둥실 높이

    private Vector3 startPos;										// 초기 생성 위치

    void Start()
    {
        startPos = transform.position;								// 제자리 회전 및 둥실거림 기준점 기억
    }

    void Update()
    {
        transform.Rotate(Vector3.up * rotationSpeed * Time.deltaTime, Space.World);	// 월드 Y축 기준 좌우 제자리 회전

        float newY = startPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;	// 사인파로 둥실거림 계산
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);	// 상하 이동 적용
    }

    void OnTriggerEnter(Collider other)
    {
        // 플레이어 캐릭터와 충돌했을 때
        FirstPersonController player = other.GetComponent<FirstPersonController>();
        if (player != null)
        {
            if (itemType == ItemType.Key)
            {
                player.AddKey();									// 열쇠 1개 획득 처리
            }
            else if (itemType == ItemType.Battery)
            {
                player.AddBattery();								// 여비 건전지 1개 획득 처리
            }

            Destroy(gameObject);									// 먹은 아이템 오브젝트 제거
        }
    }
}
