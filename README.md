# BLACKOUT : SHADOW LURKER

Unity 6(URP) 기반 3D 1인칭 생존 공포 미로 탈출 게임 프로젝트입니다.

## 개발 환경
* Unity `6000.0.60f1` (Universal Render Pipeline)
* 시작 씬: `Assets/Scenes/SampleScene.unity`

## 제외된 외부 에셋 준비 방법
라이선스상 공개 저장소 재배포가 불가능한 아래 3D 모델 에셋 4종은 저장소에서 제외되어 있습니다. 프로젝트 원본을 에디터에서 직접 실행하거나 재빌드할 경우, 아래 경로에서 에셋을 다운로드하여 지정된 폴더에 배치해야 합니다.

1. **몬스터 (`Creature Rhinoceros`)**
   * 출처: https://assetstore.unity.com/packages/3d/characters/creatures/creature-rhinoceros-102410
   * 배치 경로: `Assets/Models/Monster/` (Import 후 URP 머티리얼 변환 및 `Rhinoceros 1` 프리팹 연결 필요)

2. **출구 문 (`Old Basement Door`)**
   * 출처: https://www.cgtrader.com/items/138410/download-page
   * 배치 경로: `Assets/Models/Door/` (`Old_Basement_Door_.fbx` 및 텍스처 파일)

3. **건전지 (`Battery`)**
   * 출처: https://www.cgtrader.com/free-3d-models/electronics/other/battery-574d7a59-8834-424e-83b2-8a07c9ebb469
   * 배치 경로: `Assets/Models/Battery/` (`b1.fbx`)

4. **자물쇠 (`Animated Padlock & Key Pack`)**
   * 출처: https://raulleonvalero.itch.io/animated-padlock-key-pack-game-ready-3d-assets
   * 배치 경로: `Assets/Models/Padlock/` (`Padlock.fbx`, `Padlock2.fbx`)

## 조작 방법
* `W / A / S / D`: 이동
* `Shift`: 달리기
* `마우스`: 시점 회전
* `F`: 손전등 ON / OFF
* `R`: 여비 건전지 교체
* `E`: 출구 문 자물쇠 해제
* `ESC`: 마우스 커서 잠금 해제
