# unity-twin – 공장 디지털트윈 (Unity 3D)

core-api의 WebSocket(STOMP `/ws`)과 REST API에 연결해 공정 구역, 차량 위치, 검사 NG 차량, 설비 상태, 알람을 3D 공장 맵에 실시간으로 표시합니다.
씬이나 프리팹 없이 공장 전체를 코드로 생성하므로, 프로젝트를 열고 **Play** 만 누르면 바로 동작합니다. 서버가 꺼져 있으면 4초 뒤 오프라인 데모 시나리오로 자동 전환됩니다.

> **검증 범위** (Unity 2022.3.62f3, Windows)
> - 배치 모드로 프로젝트를 임포트했고 Core·Runtime·Editor 어셈블리가 오류 없이 컴파일됐습니다. NativeWebSocket 패키지도 정상적으로 받아졌습니다.
> - `TwinBuild.BuildWindows`로 Windows 플레이어를 빌드했습니다. 실행 파일을 데모 모드로 실행해 공장 맵, 차량, 설비 램프, 알람, HUD(한글)가 표시되는 것을 확인했습니다. 플레이어 로그에 예외는 없었습니다.
> - Unity 비의존 로직(Core)은 xUnit 35개 테스트로 검증했습니다.
> - STOMP CONNECT에 JWT를 싣는 인증 연결(아래 "인증")은 Core 단위 테스트와 웹 대시보드로 확인했고, Unity 플레이어로는 아직 다시 실행해 보지 않았습니다.
> - 실시간 모드: Windows 플레이어를 `-twinMode live`로 실행해 core-api STOMP에 연결(HUD `LIVE`)했습니다. `/topic/locations·equipments·inspections·alarms` 수신 누계가 플레이어 로그에 10초마다 남고, 차량 이동, NG → 수리, 설비 알람, REST 로그인·KPI가 표시되는 것을 확인했습니다.
> - WebGL 빌드와 Input System 패키지 전용 입력 경로(`TWIN_INPUT_SYSTEM`)는 실제로 실행하지 않았습니다.

## 주요 기능
| 기능 | 내용 |
|---|---|
| 공장 맵 | BODY, PAINT, TRIM, INSP 구역 바닥, 경계선, 구역명, 컨베이어 레일, REPAIR 분기선. 좌표와 설비 위치는 core-api 마이그레이션 SQL과 동일합니다(테스트로 대조). |
| 차량 | 프리미티브로 만든 차체와 VIN 라벨. 정상은 파랑, 검사 NG는 빨강과 경광등에 결함코드 표시, 태그 미매핑은 회색입니다. 위치 사이는 부드럽게 보간합니다. |
| 설비 | 설비 좌표마다 스택 램프를 둡니다. RUN 초록, STOP 회색, ALARM 빨강 점멸이며 생산 카운터를 표시합니다. |
| HUD | 연결 상태, Auto/Live/Demo 전환, 구역별 차량 수, OK/NG/NG율, 수리 대기, 설비 목록, 최근 알람, 선택 차량 상세를 보여줍니다. |
| REST | HUD에서 로그인하면 JWT를 발급받고 `GET /api/equipments/status`로 설비 초기 상태를, `GET /api/kpi/quality`로 품질 KPI를 30초마다 가져옵니다. |
| 카메라 | 전경, 탑뷰(웹 대시보드와 같은 방향), 검사·수리 구역 근접 프리셋과 선택 차량 추적을 지원합니다. |

## 실행
1. Unity Hub에서 **Unity 2022.3 LTS**(프로젝트 기준 `2022.3.62f3`)로 `unity-twin` 폴더를 엽니다. 다른 2022.3.x만 있으면 버전 선택 창에서 고릅니다.
   `Packages/manifest.json`에 NativeWebSocket(`https://github.com/endel/NativeWebSocket.git#upm`)이 들어 있어 자동으로 받습니다.
2. 아무 씬에서나 **Play** 를 누르면 `TwinBootstrap`이 `FactoryTwin` 오브젝트를 자동으로 만듭니다.
   빌드용 씬이 필요하면 메뉴 **SmartFactory > Create Twin Scene** 을 실행합니다. `Assets/Scenes/FactoryTwin.unity`가 만들어지고 Build Settings 첫 번째 씬으로 등록됩니다.
3. 실시간 연동은 루트 README의 실행 순서대로 인프라와 core-api를 실행하고 HUD에서 로그인한 뒤(아래 "인증"), HUD가 `LIVE`인지 확인합니다. 데이터는 시뮬레이터, 대시보드 등으로 발생시킵니다.

### 데이터 소스 모드
| 모드 | 동작 |
|---|---|
| Auto (기본) | `ws://localhost:8080/ws`에 연결을 시도하고, 4초 이상 연결되지 않으면 데모로 전환합니다. 서버가 살아나면 다시 LIVE로 돌아갑니다. |
| Live | 서버만 사용합니다(끊기면 재연결 대기). |
| Demo | 서버 없이 내장 시나리오를 재생합니다. 차량 투입, 구역 이동, 검사 NG, 수리, 재검사 OK, 출고 순서이며 설비 알람과 복구도 포함합니다. |

`FactoryTwin` 인스펙터나 실행 인자로 바꿀 수 있습니다.
```
FactoryTwin.exe -twinServer ws://192.168.0.10:8080/ws -twinMode auto -twinUser operator -twinPassword ****
```
`-twinPassword`를 주면 시작할 때 자동으로 로그인합니다.

### 인증
core-api의 WebSocket(STOMP)은 기본적으로 JWT를 요구합니다(`WS_REQUIRE_AUTH=true`). 트윈은 STOMP CONNECT 프레임의 `Authorization: Bearer <JWT>` 헤더로 토큰을 보냅니다.
- 로그인 전에는 STOMP 연결이 거부되므로 Auto 모드에서는 데모로 동작합니다. `-twinPassword` 또는 HUD로 로그인하면 바로 재연결해 `LIVE`로 바뀝니다.
- 토큰이 만료되면 HUD에서 다시 로그인합니다.
- 로컬 시연에서 인증 없이 연결하려면 core-api를 `WS_REQUIRE_AUTH=false`로 실행합니다(운영 환경에서는 사용 금지).

### 조작
| 입력 | 동작 |
|---|---|
| 좌클릭 | 차량 선택 |
| 우클릭 드래그 / Q·E | 회전 |
| 휠 클릭 드래그 / WASD·방향키 | 이동 |
| 휠 | 확대/축소 |
| 1 / 2 / 3 | 전경 / 탑뷰 / 검사·수리 구역 |
| F | 선택 차량 따라가기 |
| Esc | 선택 해제 |
| H | HUD 숨기기 |

HUD 입력란에 입력 중일 때는 단축키가 동작하지 않습니다.

## 빌드 (배치 모드)
```powershell
Unity.exe -batchmode -quit -projectPath unity-twin -executeMethod SmartFactory.Twin.Editor.TwinBuild.BuildWindows -logFile -
Unity.exe -batchmode -quit -projectPath unity-twin -executeMethod SmartFactory.Twin.Editor.TwinBuild.BuildWebGL -logFile -
```
결과물은 `unity-twin/Builds/Windows/FactoryTwin.exe`, `unity-twin/Builds/WebGL/`에 생성됩니다. 에디터 메뉴 **SmartFactory > Build** 로도 실행할 수 있습니다.

## 구조
```
Assets/
  Scripts/Core/      SmartFactory.Twin.Core (UnityEngine 비의존, noEngineReferences)
    Messages.cs        STOMP/REST 메시지 DTO (core-api 응답과 같은 필드명)
    StompFrame.cs      STOMP 1.2 프레임 직렬화/파싱 (헤더 이스케이프, NUL 종료, 하트비트)
    FactoryLayout.cs   구역, 설비 좌표, 좌표 → 구역 판정
    TwinState.cs       차량, 설비, 알람, 검사 집계 상태 + 변경 이벤트
    DemoFeed.cs        오프라인 시나리오 (고정 0.1초 스텝, 시드 고정이라 결정적)
    TwinOptions.cs     실행 인자, ws → http 주소 변환
  Scripts/Runtime/   SmartFactory.Twin (MonoBehaviour)
    FactoryTwin.cs     데이터 소스 전환, 마커 갱신, 선택, REST 연동
    StompClient.cs     NativeWebSocket 위 STOMP 클라이언트 (자동 재연결, 하트비트)
    TwinRestClient.cs  JWT 로그인, 설비 상태, KPI 조회 (UnityWebRequest)
    FactoryBuilder.cs  공장 지오메트리 절차적 생성
    VehicleMarker.cs / EquipmentMarker.cs / CameraRig.cs / TwinHud.cs / TwinInput.cs ...
  Editor/            SmartFactory.Twin.Editor (씬 생성, 배치 빌드)
Tests~/TwinCore.Tests  Core xUnit 테스트 (Unity는 ~ 폴더를 무시)
```

## 테스트
```powershell
dotnet test "unity-twin\Tests~\TwinCore.Tests"
```
테스트 대상은 다음과 같습니다.
- STOMP 프레임 처리와 TwinState 상태 전이(NG → 수리 → OK, 알람 해제)
- 데모 시나리오 결정성(프레임레이트와 무관하게 같은 결과)
- `FactoryLayout`과 `backend/core-api` 마이그레이션 SQL의 구역·설비 좌표 일치

## 한계
- WebGL 빌드는 실제로 실행하지 않았습니다(위 검증 범위 참고).
- Windows에서 Unity Mono의 DNS 조회는 호스트명 등에 한글(비ASCII)이 있으면 `Illegal byte sequence`로 실패합니다(WebSocket 오류: `Unable to connect to the remote server`). 그래서 `localhost`는 `127.0.0.1`로 바꿔 접속합니다(`TwinOptions.SocketUrl`). 원격 서버에 연결할 때도 같은 오류가 나면 `-twinServer`에 IP 주소를 지정합니다.
- 머티리얼은 프리미티브의 Standard 셰이더를 복제해 씁니다. 그래서 `ProjectSettings/GraphicsSettings.asset`의 Always Included Shaders에 Standard가 들어 있어야 합니다. 빠지면 플레이어 빌드에서 마젠타로 표시됩니다.
- WebGL 빌드에서는 OS 폰트를 쓸 수 없어 한글 라벨이 깨질 수 있습니다. 필요하면 한글 TTF를 `Assets/Resources`에 넣고 `TwinVisuals`에서 불러와야 합니다.
- 차량과 설비는 프리미티브 도형입니다. 실제 3D 모델(FBX)로 바꾸려면 `VehicleMarker`/`EquipmentMarker`의 생성부를 교체합니다.
