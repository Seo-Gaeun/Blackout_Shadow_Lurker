using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MazeGenerator : MonoBehaviour
{
    [Header("0. 스테이지 설정")]
    public int currentStage = 1;									// 현재 진행 중인 스테이지 (1 ~ 3)
    public const int MAX_STAGE = 3;									// 최대 스테이지 수
    public Material stage1WallMaterial;								// 1스테이지 벽 머티리얼 (16x16 / 콘크리트)
    public Material stage2WallMaterial;								// 2스테이지 벽 머티리얼 (20x20 / 녹슨 철판/타일)
    public Material stage3WallMaterial;								// 3스테이지 벽 머티리얼 (24x24 / 심층 미로)

    [Header("1. 고정 맵 설정")]
    public bool useFixedSeed = true;								// 체크 시 고정 미로 생성
    public int seed = 1234;											// 고정 시드 번호

    [Header("2. 미로 규격")]
    public int gridWidth = 16;										// 가로 통로 칸수 (기본 1스테이지 16)
    public int gridDepth = 16;										// 세로 통로 칸수 (기본 1스테이지 16)
    public float cellSize = 2.6f;									// 복도 너비 (2.6m)
    public float wallHeight = 3.5f;									// 벽 높이 (3.5m)
    public float wallThickness = 0.25f;								// 벽 두께 (0.25m 슬림 패널)

    [Header("3. 순환로(루프) 설정")]
    [Range(0.05f, 0.4f)]
    public float loopProbability = 0.2f;							// 추가 순환로 생성 확률

    [Header("4. 아이템 스폰 설정")]
    public int keySpawnCount = 3;									// 스폰할 열쇠 개수 (기본 3개)
    public int batterySpawnCount = 10;								// 스폰할 건전지 개수 (인스펙터 조절 가능)

    [Header("4-1. 3D 모델 프리팹 연결 (비워두면 기본 도형)")]
    public GameObject keyPrefab;									// 열쇠 3D 프리팹
    public GameObject batteryPrefab;								// 건전지 3D 프리팹
    public GameObject padlockPrefab;								// 자물쇠 3D 프리팹
    public GameObject doorPrefab;									// 출구 문 3D 프리팹
    public GameObject monsterPrefab;								// 괴물 3D 프리팹 (비워두면 검은 캡슐)

    [Header("4-2. 괴물 스폰 설정")]
    public int monsterSpawnCount = 3;								// 스테이지별 자동 세팅 (1->3마리, 2->4마리, 3->5마리)

    [Header("5. 머티리얼 및 연결")]
    public Material wallMaterial;									// 벽 머티리얼
    public Material pillarMaterial;									// 기둥 머티리얼 (비워두면 벽 머티리얼 자동 적용)
    public Transform player;										// 플레이어 Transform

    [Header("6. 출구 및 자물쇠 상태 (자동 관리)")]
    public GameObject exitDoorObject;								// 출구 문 오브젝트
    private BoxCollider exitDoorBlocker;							// 문 열리기 전 통행을 막는 충돌체
    public GameObject escapePortalObject;							// 문 너머 눈부신 발광 포탈 벽 (Cinema Exit Portal)
    public GameObject escapeFloorObject;							// 문 너머 및 문턱 눈부신 발광 바닥 패널 (Cinema Exit Floor)
    public GameObject escapeLightObject;							// 문 열릴 때 쏟아지는 탈출광
    public List<GameObject> padlocks = new List<GameObject>();		// 자물쇠 3개 리스트
    public int unlockedPadlockCount = 0;							// 현재 해제된 자물쇠 수 (0 ~ 3)
    public bool isDoorOpen = false;									// 출구 문 열림 여부

    [Header("7. 생성된 데이터")]
    public List<Vector3> itemSpawnPositions = new List<Vector3>();	// 아이템 스폰 가능 후보 좌표들

    private GameObject mazeParent;									// 미로 벽 부모 오브젝트
    private GameObject itemsParent;									// 아이템 부모 오브젝트
    private GameObject monstersParent;								// 괴물 부모 오브젝트
    private bool[,] northWalls;										// 북쪽 벽 존재 여부
    private bool[,] eastWalls;										// 동쪽 벽 존재 여부
    private Mesh cachedMeshNS;										// 가로벽 바둑판식 UV 메쉬 캐시
    private Mesh cachedMeshEW;										// 세로벽 바둑판식 UV 메쉬 캐시
    private Mesh cachedPillarMesh;									// 기둥 바둑판식 UV 메쉬 캐시

    void Start()
    {
        SetupStage(1);												// 시작 시 1스테이지 (16x16) 세팅
    }

    /// <summary>
    /// 스테이지 번호에 맞게 맵 크기와 파라미터 세팅 후 미로 생성
    /// </summary>
    public void SetupStage(int stage)
    {
        currentStage = Mathf.Clamp(stage, 1, MAX_STAGE);

        // 16x16 -> 20x20 -> 24x24 단계별 확장 (괴물 수도 3 -> 4 -> 5마리 확장)
        if (currentStage == 1)
        {
            gridWidth = 16;
            gridDepth = 16;
            batterySpawnCount = 10;
            monsterSpawnCount = 3;
            if (stage1WallMaterial != null) wallMaterial = stage1WallMaterial;
        }
        else if (currentStage == 2)
        {
            gridWidth = 20;
            gridDepth = 20;
            batterySpawnCount = 14;
            monsterSpawnCount = 4;
            if (stage2WallMaterial != null) wallMaterial = stage2WallMaterial;
        }
        else if (currentStage == 3)
        {
            gridWidth = 24;
            gridDepth = 24;
            batterySpawnCount = 18;
            monsterSpawnCount = 5;
            if (stage3WallMaterial != null) wallMaterial = stage3WallMaterial;
        }

        unlockedPadlockCount = 0;
        isDoorOpen = false;

        GenerateMaze();

        // 스크립트 Start 실행 순서와 무관하게 자물쇠 UI를 3으로 확실히 동기화
        if (player != null)
        {
            FirstPersonController fpc = player.GetComponent<FirstPersonController>();
            if (fpc != null) fpc.UpdateLockUI();
        }
    }

    [ContextMenu("미로 생성 (Generate)")]
    public void GenerateMaze()
    {
        ClearMaze();

        if (useFixedSeed)
        {
            Random.InitState(seed + (currentStage - 1) * 999);		// 스테이지마다 고유한 고정 미로 시드 적용
        }

        northWalls = new bool[gridWidth, gridDepth];
        eastWalls = new bool[gridWidth, gridDepth];
        for (int x = 0; x < gridWidth; x++)
        {
            for (int z = 0; z < gridDepth; z++)
            {
                northWalls[x, z] = true;
                eastWalls[x, z] = true;
            }
        }

        bool[,] visited = new bool[gridWidth, gridDepth];
        CarvePassages(0, 0, visited);								// DFS 기본 통로 뚫기
        AddLoops();													// 순환로 추가

        int exitX = gridWidth - 1;
        int exitZ = gridDepth - 1;
        northWalls[exitX, exitZ] = false;							// 출구 벽 개방

        BuildThinWalls(exitX, exitZ);								// 3D 얇은 벽 패널 생성
        SpawnItems(exitX, exitZ);									// 열쇠 및 건전지 무작위 배치
        SpawnMonsters();											// 그림자 괴물 스폰

        // 플레이어 시작 지점 (0, 0)으로 이동
        Vector3 startPos = GetCellCenter(0, 0) + Vector3.up * 1f;
        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.position = startPos;
            if (cc != null) cc.enabled = true;
        }

        Debug.Log($"미로 생성 완료! (면적: {gridWidth * cellSize:F1}m, 건전지: {batterySpawnCount}개, 열쇠: {keySpawnCount}개)");
    }

    [ContextMenu("미로 삭제 (Clear)")]
    public void ClearMaze()
    {
        GameObject existingMaze = GameObject.Find("Maze_Container");
        if (existingMaze != null) DestroyImmediate(existingMaze);

        GameObject existingItems = GameObject.Find("Items_Container");
        if (existingItems != null) DestroyImmediate(existingItems);

        GameObject existingMonsters = GameObject.Find("Monsters_Container");
        if (existingMonsters != null) DestroyImmediate(existingMonsters);

        if (cachedMeshNS != null) { DestroyImmediate(cachedMeshNS); cachedMeshNS = null; }
        if (cachedMeshEW != null) { DestroyImmediate(cachedMeshEW); cachedMeshEW = null; }
        if (cachedPillarMesh != null) { DestroyImmediate(cachedPillarMesh); cachedPillarMesh = null; }

        itemSpawnPositions.Clear();
        padlocks.Clear();
        unlockedPadlockCount = 0;
        isDoorOpen = false;
    }

    void CarvePassages(int cx, int cz, bool[,] visited)
    {
        visited[cx, cz] = true;
        int[] dirs = { 0, 1, 2, 3 };
        Shuffle(dirs);

        for (int i = 0; i < 4; i++)
        {
            int dir = dirs[i];
            int nx = cx;
            int nz = cz;

            if (dir == 0) nz += 1;
            else if (dir == 1) nx += 1;
            else if (dir == 2) nz -= 1;
            else if (dir == 3) nx -= 1;

            if (nx >= 0 && nx < gridWidth && nz >= 0 && nz < gridDepth && !visited[nx, nz])
            {
                if (dir == 0) northWalls[cx, cz] = false;
                else if (dir == 1) eastWalls[cx, cz] = false;
                else if (dir == 2) northWalls[nx, nz] = false;
                else if (dir == 3) eastWalls[nx, nz] = false;

                CarvePassages(nx, nz, visited);
            }
        }
    }

    void AddLoops()
    {
        for (int x = 0; x < gridWidth; x++)
        {
            for (int z = 0; z < gridDepth; z++)
            {
                if (z < gridDepth - 1 && northWalls[x, z] && Random.value < loopProbability)
                    northWalls[x, z] = false;
                if (x < gridWidth - 1 && eastWalls[x, z] && Random.value < loopProbability)
                    eastWalls[x, z] = false;
            }
        }
    }

    void BuildThinWalls(int exitX, int exitZ)
    {
        mazeParent = new GameObject("Maze_Container");
        Material wallMat = (wallMaterial != null) ? wallMaterial : GetOrCreateMaterial("Temp_Wall_Mat", new Color(0.2f, 0.2f, 0.22f));
        float halfCell = cellSize / 2f;

        for (int x = 0; x < gridWidth; x++)
        {
            for (int z = 0; z < gridDepth; z++)
            {
                Vector3 center = GetCellCenter(x, z);

                if (!((x == 0 && z == 0) || (x == exitX && z == exitZ)))
                {
                    itemSpawnPositions.Add(center + Vector3.up * 0.4f);	// 안전한 바닥 중심점 후보 저장
                }

                if (northWalls[x, z])
                {
                    Vector3 pos = new Vector3(center.x, wallHeight / 2f, center.z + halfCell);
                    Vector3 size = new Vector3(cellSize + wallThickness, wallHeight, wallThickness);
                    CreateWallPanel($"Wall_N_{x}_{z}", pos, size, wallMat);
                }

                if (eastWalls[x, z])
                {
                    Vector3 pos = new Vector3(center.x + halfCell, wallHeight / 2f, center.z);
                    Vector3 size = new Vector3(wallThickness, wallHeight, cellSize + wallThickness);
                    CreateWallPanel($"Wall_E_{x}_{z}", pos, size, wallMat);
                }
            }
        }

        for (int x = 0; x < gridWidth; x++)
        {
            Vector3 center = GetCellCenter(x, 0);
            Vector3 pos = new Vector3(center.x, wallHeight / 2f, center.z - halfCell);
            Vector3 size = new Vector3(cellSize + wallThickness, wallHeight, wallThickness);
            CreateWallPanel($"Wall_Outer_S_{x}", pos, size, wallMat);
        }

        for (int z = 0; z < gridDepth; z++)
        {
            Vector3 center = GetCellCenter(0, z);
            Vector3 pos = new Vector3(center.x - halfCell, wallHeight / 2f, center.z);
            Vector3 size = new Vector3(wallThickness, wallHeight, cellSize + wallThickness);
            CreateWallPanel($"Wall_Outer_W_{z}", pos, size, wallMat);
        }

        BuildPillars(exitX, exitZ, wallMat);						// 벽 모서리 및 교차점마다 입체 기둥(Pillar) 세우기
        BuildExitDoorAndPadlocks(exitX, exitZ);						// 출구 문 세팅
    }

    void CreateWallPanel(string name, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.transform.parent = mazeParent.transform;
        wall.transform.position = pos;
        wall.transform.localScale = size;
        if (mat != null) wall.GetComponent<MeshRenderer>().material = mat;

        // 벽 크기에 비례하는 바둑판식 UV 메쉬 적용 (얇은 모서리 찌그러짐 100% 방지)
        Mesh proportionalMesh = GetOrCreateWallMesh(size);
        if (proportionalMesh != null)
        {
            wall.GetComponent<MeshFilter>().sharedMesh = proportionalMesh;
        }
    }

    /// <summary>
    /// 벽의 물리적 크기(미터)에 맞춰 텍스처를 바둑판식으로 균일하게 매핑하는 메쉬 캐싱
    /// </summary>
    Mesh GetOrCreateWallMesh(Vector3 size)
    {
        bool isNS = size.x > size.z;
        if (isNS && cachedMeshNS != null) return cachedMeshNS;
        if (!isNS && cachedMeshEW != null) return cachedMeshEW;

        // 기본 큐브 메쉬 복제
        GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh baseMesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
        Mesh newMesh = Instantiate(baseMesh);
        DestroyImmediate(tempCube);

        Vector3[] normals = newMesh.normals;
        Vector2[] uvs = newMesh.uv;
        Vector2[] newUVs = new Vector2[uvs.Length];

        // 복도 너비(cellSize)를 1타일 기준으로 비례 계산하여 왜곡 완전 제거
        float baseTileUnit = cellSize > 0f ? cellSize : 2.5f;

        for (int i = 0; i < uvs.Length; i++)
        {
            Vector3 n = normals[i];
            float w = 1f;
            float h = 1f;

            if (Mathf.Abs(n.x) > 0.5f)
            {
                // 좌/우 옆면: 가로 폭 = size.z, 세로 높이 = size.y
                w = size.z / baseTileUnit;
                h = size.y / baseTileUnit;
            }
            else if (Mathf.Abs(n.z) > 0.5f)
            {
                // 앞/뒷면: 가로 폭 = size.x, 세로 높이 = size.y
                w = size.x / baseTileUnit;
                h = size.y / baseTileUnit;
            }
            else
            {
                // 윗/아랫면: 가로 폭 = size.x, 세로 깊이 = size.z
                w = size.x / baseTileUnit;
                h = size.z / baseTileUnit;
            }

            newUVs[i] = new Vector2(uvs[i].x * w, uvs[i].y * h);
        }

        newMesh.uv = newUVs;
        newMesh.name = isNS ? "WallMesh_NS_Proportional" : "WallMesh_EW_Proportional";

        if (isNS) cachedMeshNS = newMesh;
        else cachedMeshEW = newMesh;

        return newMesh;
    }

    /// <summary>
    /// 벽 교차점 및 모서리마다 입체 사각 기둥(Pillar) 자동 생성
    /// </summary>
    void BuildPillars(int exitX, int exitZ, Material wallMat)
    {
        Material activePillarMat = (pillarMaterial != null) ? pillarMaterial : wallMat;
        float totalWidth = gridWidth * cellSize;
        float totalDepth = gridDepth * cellSize;
        float startX = -totalWidth / 2f;
        float startZ = -totalDepth / 2f;
        float pillarThickness = wallThickness + 0.13f;						// 0.25m + 0.13m = 0.38m (사방으로 볼록 돌출)
        float pillarHeight = wallHeight * 1.02f;

        Vector3 pillarSize = new Vector3(pillarThickness, pillarHeight, pillarThickness);

        for (int ix = 0; ix <= gridWidth; ix++)
        {
            for (int iz = 0; iz <= gridDepth; iz++)
            {
                // 이 격자 교차점에 연결된 벽이 1개라도 있는지 확인
                bool hasConnectingWall = false;

                // 1. 북쪽 방향 벽 (+Z)
                if (iz < gridDepth)
                {
                    if (ix == 0 || ix == gridWidth) hasConnectingWall = true;
                    else if (eastWalls[ix - 1, iz]) hasConnectingWall = true;
                }

                // 2. 남쪽 방향 벽 (-Z)
                if (iz > 0)
                {
                    if (ix == 0 || ix == gridWidth) hasConnectingWall = true;
                    else if (eastWalls[ix - 1, iz - 1]) hasConnectingWall = true;
                }

                // 3. 동쪽 방향 벽 (+X)
                if (ix < gridWidth)
                {
                    if (iz == 0) hasConnectingWall = true;
                    else if (iz == gridDepth)
                    {
                        if (ix != exitX) hasConnectingWall = true;
                    }
                    else if (northWalls[ix, iz - 1]) hasConnectingWall = true;
                }

                // 4. 서쪽 방향 벽 (-X)
                if (ix > 0)
                {
                    if (iz == 0) hasConnectingWall = true;
                    else if (iz == gridDepth)
                    {
                        if (ix - 1 != exitX) hasConnectingWall = true;
                    }
                    else if (northWalls[ix - 1, iz - 1]) hasConnectingWall = true;
                }

                if (hasConnectingWall)
                {
                    Vector3 pillarPos = new Vector3(startX + ix * cellSize, pillarHeight / 2f, startZ + iz * cellSize);
                    GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pillar.name = $"Pillar_{ix}_{iz}";
                    pillar.transform.parent = mazeParent.transform;
                    pillar.transform.position = pillarPos;
                    pillar.transform.localScale = pillarSize;
                    if (activePillarMat != null) pillar.GetComponent<MeshRenderer>().material = activePillarMat;

                    // 바둑판식 UV 메쉬 적용
                    Mesh propMesh = GetOrCreatePillarMesh(pillarSize);
                    if (propMesh != null)
                    {
                        pillar.GetComponent<MeshFilter>().sharedMesh = propMesh;
                    }
                }
            }
        }
    }

    /// <summary>
    /// 기둥 전용 바둑판식 UV 메쉬 생성 및 캐싱
    /// </summary>
    Mesh GetOrCreatePillarMesh(Vector3 size)
    {
        if (cachedPillarMesh != null) return cachedPillarMesh;

        GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh baseMesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
        Mesh newMesh = Instantiate(baseMesh);
        DestroyImmediate(tempCube);

        Vector3[] normals = newMesh.normals;
        Vector2[] uvs = newMesh.uv;
        Vector2[] newUVs = new Vector2[uvs.Length];

        float baseTileUnit = cellSize > 0f ? cellSize : 2.5f;

        for (int i = 0; i < uvs.Length; i++)
        {
            Vector3 n = normals[i];
            float w = 1f;
            float h = 1f;

            if (Mathf.Abs(n.x) > 0.5f || Mathf.Abs(n.z) > 0.5f)
            {
                // 기둥 4면은 모두 가로=pillarThickness, 세로=pillarHeight
                w = size.x / baseTileUnit;
                h = size.y / baseTileUnit;
            }
            else
            {
                // 윗/아랫면
                w = size.x / baseTileUnit;
                h = size.z / baseTileUnit;
            }

            newUVs[i] = new Vector2(uvs[i].x * w, uvs[i].y * h);
        }

        newMesh.uv = newUVs;
        newMesh.name = "PillarMesh_Proportional";
        cachedPillarMesh = newMesh;
        return newMesh;
    }

    void BuildExitDoorAndPadlocks(int exitX, int exitZ)
    {
        Vector3 cellCenter = GetCellCenter(exitX, exitZ);
        float wallZ = cellCenter.z + (cellSize / 2f);

        GameObject exitArea = new GameObject("Exit_Area");
        exitArea.transform.parent = mazeParent.transform;
        exitArea.transform.position = cellCenter;

        // 1. 출구 문 본체 (프리팹 연결 시 3D 문 모델, 미연결 시 기본 큐브)
        if (doorPrefab != null)
        {
            Quaternion doorRot = doorPrefab.transform.rotation * Quaternion.Euler(0f, 180f, 0f);	// 정면이 플레이어를 향하도록 180도 회전
            exitDoorObject = Instantiate(doorPrefab, new Vector3(cellCenter.x, 1.5f, wallZ), doorRot, exitArea.transform);
            exitDoorObject.name = "Exit_Door";

            // 문 위쪽 빈 공간을 둥근 반원 아치가 파인 사각형 벽돌 틀로 완벽하게 메움
            CreateArchSpandrelWall(exitArea.transform, new Vector3(cellCenter.x, 0f, wallZ));
        }
        else
        {
            exitDoorObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            exitDoorObject.name = "Exit_Door";
            exitDoorObject.transform.parent = exitArea.transform;
            exitDoorObject.transform.position = new Vector3(cellCenter.x, wallHeight / 2f, wallZ);
            exitDoorObject.transform.localScale = new Vector3(cellSize * 0.95f, wallHeight * 0.96f, wallThickness * 1.2f);
            Material doorMat = GetOrCreateMaterial("Temp_Door_Mat", new Color(0.35f, 0.15f, 0.12f));
            exitDoorObject.GetComponent<MeshRenderer>().material = doorMat;
        }

        // 문이 열리기 전까지 플레이어 통행을 확실히 막아주는 투명 충돌체 (스케일 독립)
        GameObject blockerObj = new GameObject("Exit_Door_Blocker");
        blockerObj.transform.parent = exitArea.transform;
        blockerObj.transform.position = new Vector3(cellCenter.x, wallHeight / 2f, wallZ);
        exitDoorBlocker = blockerObj.AddComponent<BoxCollider>();
        exitDoorBlocker.size = new Vector3(cellSize, wallHeight, wallThickness * 1.4f);

        // 2. 비상구 유도등 (아치 벽 상단 벽돌 정중앙에 밀착 배치)
        GameObject exitSign = GameObject.CreatePrimitive(PrimitiveType.Cube);
        exitSign.name = "Exit_Sign";
        exitSign.transform.parent = exitArea.transform;
        float signY = (doorPrefab != null) ? wallHeight - 0.38f : wallHeight + 0.2f;
        float signZ = (doorPrefab != null) ? wallZ - (wallThickness / 2f + 0.04f) : wallZ - 0.1f;
        exitSign.transform.position = new Vector3(cellCenter.x, signY, signZ);
        exitSign.transform.localScale = (doorPrefab != null) ? new Vector3(0.95f, 0.22f, 0.08f) : new Vector3(1.0f, 0.35f, 0.12f);
        Material signMat = CreateEmissiveMaterial("Temp_ExitSign_Mat", new Color(0.1f, 1.0f, 0.35f), 3.0f);
        exitSign.GetComponent<MeshRenderer>().material = signMat;

        // 비상구 초록 유도등
        GameObject signLightObj = new GameObject("Exit_Light");
        signLightObj.transform.parent = exitArea.transform;
        signLightObj.transform.position = new Vector3(cellCenter.x, wallHeight - 0.3f, wallZ - 0.5f);
        Light signLight = signLightObj.AddComponent<Light>();
        signLight.type = LightType.Point;
        signLight.color = new Color(0.15f, 1f, 0.35f);
        signLight.range = 10f;
        signLight.intensity = 8.0f;

        // 3. 자물쇠 3개 걸기 (양쪽 문이 맞닿는 중앙 틈새를 따라 세로 3개 배치)
        padlocks.Clear();
        Material lockMat = GetOrCreateMaterial("Temp_Lock_Mat", new Color(0.85f, 0.7f, 0.15f));
        float[] lockHeightsY = { 1.85f, 1.35f, 0.85f };

        for (int i = 0; i < 3; i++)
        {
            Vector3 lockPos = new Vector3(cellCenter.x, lockHeightsY[i], wallZ - (wallThickness * 0.6f + 0.08f));
            GameObject padlock;

            if (padlockPrefab != null)
            {
                Quaternion lockRot = Quaternion.Euler(0f, 180f, 0f) * padlockPrefab.transform.rotation;	// 열쇠 구멍 정면이 플레이어를 향하도록 180도 회전
                padlock = Instantiate(padlockPrefab, lockPos, lockRot, exitArea.transform);
            }
            else
            {
                padlock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                padlock.transform.parent = exitArea.transform;
                padlock.transform.position = lockPos;
                padlock.transform.localScale = new Vector3(0.2f, 0.3f, 0.12f);
                padlock.GetComponent<MeshRenderer>().material = lockMat;
            }

            padlock.name = $"Padlock_{i + 1}";
            padlocks.Add(padlock);
        }

        // 4-1. 문 너머의 눈부신 발광 출구 터널/블록 (두께 14m 거대 공간으로 미로 밖 허공 완벽 차단)
        escapePortalObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        escapePortalObject.name = "Escape_Light_Portal";
        escapePortalObject.transform.parent = exitArea.transform;
        float portalDepth = 14.0f;											// 14m 깊이의 거대한 빛의 터널
        escapePortalObject.transform.position = new Vector3(cellCenter.x, wallHeight / 2f, wallZ + (portalDepth / 2f));
        escapePortalObject.transform.localScale = new Vector3(cellSize * 1.5f, wallHeight * 1.5f, portalDepth);
        Material portalMat = CreateEmissiveMaterial("Temp_EscapePortal_Mat", new Color(1f, 0.98f, 0.88f), 8.0f);
        escapePortalObject.GetComponent<MeshRenderer>().material = portalMat;
        Destroy(escapePortalObject.GetComponent<BoxCollider>());		// 플레이어가 빛 속으로 걸어 들어갈 수 있게 콜라이더 제거
        escapePortalObject.SetActive(false);							// 문 열리기 전까지 비활성화

        // 4-2. 문턱부터 빛 속까지 바닥을 하얗게 덮는 발광 바닥 패널 (아래를 내려다보아도 완벽한 순백빛)
        escapeFloorObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        escapeFloorObject.name = "Escape_Light_Floor";
        escapeFloorObject.transform.parent = exitArea.transform;
        float floorLength = portalDepth + 2.0f;
        escapeFloorObject.transform.position = new Vector3(cellCenter.x, 0.02f, wallZ - 0.5f + (floorLength / 2f));
        escapeFloorObject.transform.localScale = new Vector3(cellSize * 1.4f, 0.02f, floorLength);
        escapeFloorObject.GetComponent<MeshRenderer>().material = portalMat;
        Destroy(escapeFloorObject.GetComponent<BoxCollider>());			// 이동을 방해하지 않도록 콜라이더 제거
        escapeFloorObject.SetActive(false);								// 문 열리기 전까지 비활성화

        // 5. 복도 안쪽으로 쏟아지는 강력한 탈출 조명 (복도 바닥/벽면을 황금빛으로 물들임)
        GameObject escapeLightObj = new GameObject("Escape_Bright_Light");
        escapeLightObj.transform.parent = exitArea.transform;
        escapeLightObj.transform.position = new Vector3(cellCenter.x, wallHeight * 0.65f, wallZ - 0.2f); // 문턱에서 복도 방향으로 빛 쏘기

        // 복도 멀리까지 뻗어나가는 강력한 Spot Light
        Light escapeSpot = escapeLightObj.AddComponent<Light>();
        escapeSpot.type = LightType.Spot;
        escapeSpot.spotAngle = 95f;
        escapeSpot.innerSpotAngle = 55f;
        escapeSpot.range = 30f;
        escapeSpot.intensity = 80f;										// 어둠을 완전히 뚫고 들어오는 강렬한 밝기
        escapeSpot.color = new Color(1f, 0.96f, 0.85f);					// 따뜻한 황금빛 햇살
        escapeLightObj.transform.rotation = Quaternion.Euler(12f, 180f, 0f);	// 복도 쪽(-Z) 바닥을 향해 비추기

        // 문턱 주변을 화사하게 감싸는 Point Light 보조광
        GameObject pointLightObj = new GameObject("Escape_Door_Glow");
        pointLightObj.transform.parent = escapeLightObj.transform;
        pointLightObj.transform.position = new Vector3(cellCenter.x, wallHeight / 2f, wallZ - 0.4f);
        Light doorGlow = pointLightObj.AddComponent<Light>();
        doorGlow.type = LightType.Point;
        doorGlow.range = 12f;
        doorGlow.intensity = 40f;
        doorGlow.color = new Color(1f, 0.95f, 0.82f);

        escapeLightObject = escapeLightObj;
        escapeLightObject.SetActive(false);								// 3개 자물쇠 해제 전까지 비활성화
    }

    /// <summary>
    /// 열쇠 3개와 건전지 10여 개를 안전한 미로 복도에 무작위 분산 배치
    /// </summary>
    void SpawnItems(int exitX, int exitZ)
    {
        itemsParent = new GameObject("Items_Container");

        // 후보 위치 셔플
        List<Vector3> spawnPool = new List<Vector3>(itemSpawnPositions);
        for (int i = spawnPool.Count - 1; i > 0; i--)
        {
            int r = Random.Range(0, i + 1);
            Vector3 temp = spawnPool[i];
            spawnPool[i] = spawnPool[r];
            spawnPool[r] = temp;
        }

        int poolIndex = 0;

        // 1. 열쇠 3개 스폰 (프리팹 연결 시 3D 열쇠, 미연결 시 황금 큐브)
        Material keyMat = CreateEmissiveMaterial("Temp_Key_Mat", new Color(1.0f, 0.82f, 0.1f), 2.5f);
        for (int i = 0; i < keySpawnCount && poolIndex < spawnPool.Count; i++)
        {
            Vector3 pos = spawnPool[poolIndex++];
            CreateItemObject($"Key_{i + 1}", pos, ItemType.Key, keyPrefab, new Vector3(0.35f, 0.35f, 0.35f), keyMat, new Color(1f, 0.85f, 0.2f));
        }

        // 2. 건전지 10여 개 스폰 (프리팹 연결 시 3D 건전지, 미연결 시 초록 큐브)
        Material batteryMat = CreateEmissiveMaterial("Temp_Battery_Mat", new Color(0.2f, 0.95f, 0.4f), 2.0f);
        for (int i = 0; i < batterySpawnCount && poolIndex < spawnPool.Count; i++)
        {
            Vector3 pos = spawnPool[poolIndex++];
            CreateItemObject($"Battery_{i + 1}", pos, ItemType.Battery, batteryPrefab, new Vector3(0.25f, 0.45f, 0.25f), batteryMat, new Color(0.2f, 1f, 0.4f));
        }
    }

    void CreateItemObject(string name, Vector3 pos, ItemType type, GameObject prefab, Vector3 fallbackSize, Material fallbackMat, Color lightColor)
    {
        GameObject item;
        if (prefab != null)
        {
            item = Instantiate(prefab, pos, prefab.transform.rotation, itemsParent.transform);
        }
        else
        {
            item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.transform.parent = itemsParent.transform;
            item.transform.position = pos;
            item.transform.localScale = fallbackSize;
            if (fallbackMat != null) item.GetComponent<MeshRenderer>().material = fallbackMat;
        }
        item.name = name;

        // 충돌체: 닿으면 먹을 수 있도록 Trigger 처리
        BoxCollider collider = item.GetComponent<BoxCollider>();
        if (collider == null) collider = item.AddComponent<BoxCollider>();
        collider.isTrigger = true;

        // 프리팹 스케일과 무관하게 월드 기준 약 0.9m 반경의 쾌적한 줍기 판정 적용
        Vector3 s = item.transform.localScale;
        collider.size = new Vector3(0.9f / Mathf.Max(0.01f, Mathf.Abs(s.x)),
                                    0.9f / Mathf.Max(0.01f, Mathf.Abs(s.y)),
                                    0.9f / Mathf.Max(0.01f, Mathf.Abs(s.z)));

        Rigidbody rb = item.GetComponent<Rigidbody>();					// CharacterController와 충돌 감지를 위한 Rigidbody
        if (rb == null) rb = item.AddComponent<Rigidbody>();
        rb.isKinematic = true;											// 중력 없이 트리거 감지만 수행

        // 은은한 자체 불빛 (어둠 속에서 반짝이되 벽 너머로 새지 않는 반경)
        Light itemLight = item.AddComponent<Light>();
        itemLight.type = LightType.Point;
        itemLight.color = lightColor;
        itemLight.range = 1.35f;
        itemLight.intensity = 1.5f;

        // 아이템 제자리 회전 및 획득 스크립트 장착
        ItemPickup pickup = item.AddComponent<ItemPickup>();
        pickup.itemType = type;
    }

    /// <summary>
    /// 아치형 문 위쪽 빈 공간을 둥근 반원 아치가 파인 사각형 벽돌 틀로 생성 (비례 UV 적용)
    /// </summary>
    void CreateArchSpandrelWall(Transform parent, Vector3 basePos)
    {
        GameObject archObj = new GameObject("Exit_Arch_Wall");
        archObj.transform.parent = parent;
        archObj.transform.position = basePos;

        MeshFilter mf = archObj.AddComponent<MeshFilter>();
        MeshRenderer mr = archObj.AddComponent<MeshRenderer>();
        if (wallMaterial != null) mr.material = wallMaterial;

        int segments = 24;
        float radius = cellSize / 2f;									// 문 너비 절반 (1.25m)
        float archStartY = 1.48f;										// 반원 아치가 시작되는 높이
        float topY = wallHeight;										// 일반 미로 벽과 100% 동일한 상단 높이
        float halfT = wallThickness / 2f;								// 벽 두께 절반

        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        for (int i = 0; i < segments; i++)
        {
            float t0 = Mathf.PI * i / segments;
            float t1 = Mathf.PI * (i + 1) / segments;

            float x0 = radius * Mathf.Cos(t0);
            float y0 = archStartY + radius * Mathf.Sin(t0);
            float x1 = radius * Mathf.Cos(t1);
            float y1 = archStartY + radius * Mathf.Sin(t1);

            Vector2 uvA0 = new Vector2((x0 + radius) / wallHeight, y0 / wallHeight);
            Vector2 uvT0 = new Vector2((x0 + radius) / wallHeight, topY / wallHeight);
            Vector2 uvA1 = new Vector2((x1 + radius) / wallHeight, y1 / wallHeight);
            Vector2 uvT1 = new Vector2((x1 + radius) / wallHeight, topY / wallHeight);

            // 앞면 (-Z)
            AddQuad(new Vector3(x1, y1, -halfT), new Vector3(x1, topY, -halfT), new Vector3(x0, topY, -halfT), new Vector3(x0, y0, -halfT),
                    uvA1, uvT1, uvT0, uvA0);

            // 뒷면 (+Z)
            AddQuad(new Vector3(x0, y0, halfT), new Vector3(x0, topY, halfT), new Vector3(x1, topY, halfT), new Vector3(x1, y1, halfT),
                    uvA0, uvT0, uvT1, uvA1);

            // 윗면 (+Y)
            AddQuad(new Vector3(x1, topY, -halfT), new Vector3(x1, topY, halfT), new Vector3(x0, topY, halfT), new Vector3(x0, topY, -halfT),
                    new Vector2(x1 / wallHeight, 0f), new Vector2(x1 / wallHeight, wallThickness / wallHeight),
                    new Vector2(x0 / wallHeight, wallThickness / wallHeight), new Vector2(x0 / wallHeight, 0f));

            // 아치 안쪽 곡면 (아래쪽에서 올려다보는 면)
            AddQuad(new Vector3(x1, y1, halfT), new Vector3(x1, y1, -halfT), new Vector3(x0, y0, -halfT), new Vector3(x0, y0, halfT),
                    new Vector2(0f, wallThickness / wallHeight), new Vector2(0f, 0f),
                    new Vector2(0.15f, 0f), new Vector2(0.15f, wallThickness / wallHeight));
        }

        Mesh mesh = new Mesh();
        mesh.name = "Procedural_Arch_Wall_Mesh";
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
    }

    /// <summary>
    /// 플레이어가 E키를 눌렀을 때 자물쇠 1개씩 순차 해제 (기획 반영)
    /// </summary>
    public bool UnlockOnePadlock()
    {
        if (unlockedPadlockCount < padlocks.Count)
        {
            if (padlocks[unlockedPadlockCount] != null)
            {
                padlocks[unlockedPadlockCount].SetActive(false);		// 자물쇠 1개 사라짐
            }
            unlockedPadlockCount++;
            Debug.Log($"자물쇠 해제 성공! ({unlockedPadlockCount} / {padlocks.Count})");

            // 3개 모두 해제 완료 시 문 개방
            if (unlockedPadlockCount >= padlocks.Count)
            {
                OpenExitDoor();
            }
            return true;
        }
        return false;
    }

    /// <summary>
    /// 모든 자물쇠 해제 시 문이 열리고 환한 탈출의 빛이 쏟아져 나옴
    /// </summary>
    public void OpenExitDoor()
    {
        isDoorOpen = true;

        if (exitDoorBlocker != null)
        {
            exitDoorBlocker.enabled = false;							// 통행 차단 충돌체 해제
        }

        if (exitDoorObject != null)
        {
            Transform leftDoor = exitDoorObject.transform.Find("Big_Door_L");
            Transform rightDoor = exitDoorObject.transform.Find("Big_Door_R");

            if (leftDoor != null && rightDoor != null)
            {
                StartCoroutine(AnimateDoubleDoorOpen(leftDoor, rightDoor));	// 양문형 문짝 스르륵 열림 연출
            }
            else
            {
                exitDoorObject.SetActive(false);						// 기본 도형일 경우 즉시 숨김
            }
        }

        if (escapePortalObject != null)
        {
            escapePortalObject.SetActive(true);							// 눈부신 찬란한 발광 포탈 벽 활성화!
        }

        if (escapeFloorObject != null)
        {
            escapeFloorObject.SetActive(true);							// 바닥까지 순백으로 빛나는 발광 바닥 활성화!
        }

        if (escapeLightObject != null)
        {
            escapeLightObject.SetActive(true);							// 복도로 쏟아지는 탈출광 활성화!
        }

        Debug.Log("모든 자물쇠 해제 완료! 출구 문이 열리고 환한 탈출의 빛이 쏟아집니다!");
    }

    /// <summary>
    /// 양문형 출구 문짝이 안쪽으로 부드럽게 90도 열리는 코루틴 연출
    /// </summary>
    IEnumerator AnimateDoubleDoorOpen(Transform leftDoor, Transform rightDoor)
    {
        float duration = 5.0f;											// 5초 동안 문 열림 효과음과 맞춰 개방
        float elapsed = 0f;
        float rotatedSoFar = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);				// 부드러운 가감속
            float targetAngle = smoothT * 95f;
            float deltaAngle = targetAngle - rotatedSoFar;
            rotatedSoFar = targetAngle;

            if (leftDoor != null) leftDoor.Rotate(Vector3.up, deltaAngle, Space.World);
            if (rightDoor != null) rightDoor.Rotate(Vector3.up, -deltaAngle, Space.World);

            yield return null;
        }
    }

    Vector3 GetCellCenter(int gx, int gz)
    {
        float totalWidth = gridWidth * cellSize;
        float totalDepth = gridDepth * cellSize;
        float startX = -totalWidth / 2f + cellSize / 2f;
        float startZ = -totalDepth / 2f + cellSize / 2f;
        return new Vector3(startX + gx * cellSize, 0f, startZ + gz * cellSize);
    }

    Material GetOrCreateMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader);
        mat.name = name;
        mat.color = color;
        return mat;
    }

    Material CreateEmissiveMaterial(string name, Color baseColor, float emissionIntensity)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader);
        mat.name = name;
        mat.color = baseColor;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", baseColor * emissionIntensity);
        mat.SetFloat("_Cull", 0f);									// 양면 렌더링 (Cull Off: 내부로 들어가도 사방이 하얀 빛)
        return mat;
    }

    void Shuffle(int[] array)
    {
        for (int i = array.Length - 1; i > 0; i--)
        {
            int r = Random.Range(0, i + 1);
            int temp = array[i];
            array[i] = array[r];
            array[r] = temp;
        }
    }

    /// <summary>
    /// 플레이어 시작 지점에서 충분히 떨어진 미로 구역에 그림자 괴물 스폰
    /// </summary>
    void SpawnMonsters()
    {
        monstersParent = new GameObject("Monsters_Container");

        List<Vector2Int> farCells = new List<Vector2Int>();
        for (int x = 0; x < gridWidth; x++)
        {
            for (int z = 0; z < gridDepth; z++)
            {
                if (x >= gridWidth / 2 || z >= gridDepth / 2)		// 시작점 (0, 0)에서 절반 이상 떨어진 안전한 위치
                {
                    farCells.Add(new Vector2Int(x, z));
                }
            }
        }

        if (farCells.Count == 0) return;

        Material blackMat = GetOrCreateMaterial("Monster_Black_Mat", new Color(0.02f, 0.02f, 0.03f));
        blackMat.SetFloat("_Smoothness", 0.05f);

        for (int i = 0; i < monsterSpawnCount; i++)
        {
            Vector2Int cell = farCells[Random.Range(0, farCells.Count)];
            Vector3 floorPos = GetCellCenter(cell.x, cell.y);

            GameObject monster;
            if (monsterPrefab != null)
            {
                monster = Instantiate(monsterPrefab, floorPos, Quaternion.identity, monstersParent.transform);
            }
            else
            {
                monster = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                monster.transform.parent = monstersParent.transform;
                monster.transform.position = floorPos + Vector3.up * 1.0f;
                monster.transform.localScale = new Vector3(0.75f, 1.0f, 0.75f);
                monster.GetComponent<MeshRenderer>().material = blackMat;
            }
            monster.name = $"ShadowMonster_{i + 1}";

            // 플레이어 접촉 시 습격(Game Over) 판정용 Trigger 설정
            Collider col = monster.GetComponent<Collider>();
            if (col == null) col = monster.AddComponent<CapsuleCollider>();
            col.isTrigger = true;

            Rigidbody rb = monster.GetComponent<Rigidbody>();
            if (rb == null) rb = monster.AddComponent<Rigidbody>();
            rb.isKinematic = true;

            MonsterAI ai = monster.GetComponent<MonsterAI>();
            if (ai == null) ai = monster.AddComponent<MonsterAI>();
            ai.Initialize(this, player);
        }
    }

    public Vector3 GetCellCenterWorld(int gx, int gz)
    {
        return GetCellCenter(gx, gz);
    }

    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        float totalWidth = gridWidth * cellSize;
        float totalDepth = gridDepth * cellSize;
        float startX = -totalWidth / 2f + cellSize / 2f;
        float startZ = -totalDepth / 2f + cellSize / 2f;

        int gx = Mathf.Clamp(Mathf.RoundToInt((worldPos.x - startX) / cellSize), 0, gridWidth - 1);
        int gz = Mathf.Clamp(Mathf.RoundToInt((worldPos.z - startZ) / cellSize), 0, gridDepth - 1);
        return new Vector2Int(gx, gz);
    }

    /// <summary>
    /// 현재 칸에서 벽이 열려 있어 괴물이 이동 가능한 인접 칸 목록 반환
    /// </summary>
    public List<Vector2Int> GetWalkableNeighbors(int gx, int gz)
    {
        List<Vector2Int> result = new List<Vector2Int>();
        if (northWalls == null || eastWalls == null) return result;

        // 북쪽 (+Z): 출구 문 밖으로 나가지 않도록 gridDepth - 1 경계 확인
        if (gz + 1 < gridDepth && !northWalls[gx, gz])
            result.Add(new Vector2Int(gx, gz + 1));

        // 남쪽 (-Z)
        if (gz - 1 >= 0 && !northWalls[gx, gz - 1])
            result.Add(new Vector2Int(gx, gz - 1));

        // 동쪽 (+X)
        if (gx + 1 < gridWidth && !eastWalls[gx, gz])
            result.Add(new Vector2Int(gx + 1, gz));

        // 서쪽 (-X)
        if (gx - 1 >= 0 && !eastWalls[gx - 1, gz])
            result.Add(new Vector2Int(gx - 1, gz));

        return result;
    }
}
