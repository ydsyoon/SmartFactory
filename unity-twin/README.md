# unity-twin – 공장 디지털트윈 (Unity 3D)

core-api의 WebSocket(STOMP `/ws`)과 REST API에 연결해 공정 구역, 차량 위치, 검사 NG 차량, 설비 상태, 알람을 3D 공장 맵에 실시간으로 표시합니다.
씬이나 프리팹 없이 공장 전체를 코드로 생성하므로, 프로젝트를 열고 **Play** 만 누르면 바로 동작합니다. 서버가 꺼져 있으면 4초 뒤 오프라인 데모 시나리오로 자동 전환됩니다.

> **검증 범위** (Unity 2022.3.62f3, Windows)
> - 배치 모드로 프로젝트를 임포트했고 Core·Runtime·Editor 어셈블리가 오류 없이 컴파일됐습니다. NativeWebSocket 패키지도 정상적으로 받아졌습니다.
> - `TwinBuild.BuildWindows`로 Windows 플레이어를 빌드했습니다. 실행 파일을 데모 모드로 실행해 공장 맵, 차량, 설비 램프, 알람, HUD(한글)가 표시되는 것을 확인했습니다. 플레이어 로그에 예외는 없었습니다.
> - Unity 비의존 로직(Core)은 xUnit 테스트(현재 82개)로 검증했습니다.
> - 실시간 모드: `scripts\start-all.ps1 -WithSimulator`로 전체 스택을 띄우고 Windows 플레이어를 `-twinMode live -twinUser admin`으로 실행했습니다. JWT STOMP 연결 → `GET /api/twin/snapshot`(seq 139, 엔티티 40개) → `/topic/twin/delta` 델타 동기화(seq 242까지 연속)가 플레이어 로그와 HUD `동기화: 델타 동기화 seq N`으로 확인됐습니다. 차량 이동, 설비 상태·OEE·STALE, 알람, 품질 KPI, 명령 패널도 표시됐습니다.
> - 데모 모드에서 라인 분석, 원인 진단, What-if, 체류 히트맵, 타임라인 리플레이와 LIVE 자동 복귀를 스크린샷으로 확인했습니다.
> - 델타 갭 catch-up과 410 → 스냅샷 재동기화는 Core 단위 테스트와 core-api 통합 테스트로 검증했고, 플레이어에서 강제로 재현하지는 않았습니다. 설비 명령의 2인 승인 흐름도 core-api 통합 테스트로 검증했습니다.
> - WebGL 빌드와 Input System 패키지 전용 입력 경로(`TWIN_INPUT_SYSTEM`)는 실제로 실행하지 않았습니다.
> - 실사 모드(URP 14): 배치 모드로 `TwinRenderSetup` 적용과 Windows 빌드를 마쳤습니다. `-twinCapture`로 자동 캡처한 8장(전경, 차체·도장·의장·검사 공정, 차량 근접, 출하 야드, HUD)과 `-twinVisual simple` 화면을 직접 확인했습니다. Core xUnit 82개 테스트가 통과합니다.

## 실사 모드
URP와 코드로 생성한 상세 메시를 사용합니다. 외부 에셋은 쓰지 않습니다. Core 계층(동기화, 타임라인, 분석)은 그대로 두고 표현 계층만 바꿨으며, 기존 프리미티브 표현은 `Simple` 모드로 남아 있습니다.

| 차체 공정 | 도장 공정 |
|---|---|
| ![차체](../docs/screenshots/06a-twin-real-body.jpg) | ![도장](../docs/screenshots/06b-twin-real-paint.jpg) |
| **의장 라인** | **검사·수리** |
| ![의장](../docs/screenshots/06c-twin-real-trim.jpg) | ![검사](../docs/screenshots/06d-twin-real-inspection.jpg) |
| **차량 근접** | **출하 야드** |
| ![근접](../docs/screenshots/06e-twin-real-closeup.jpg) | ![야드](../docs/screenshots/06f-twin-real-yard.jpg) |

| 요소 | 내용 |
|---|---|
| 차량 | 세단, SUV, 해치백 3종의 절차적 메시(라운드 차체, 휠·타이어, 유리, 램프, 미러)입니다. 공정 단계별로 다르게 그립니다. BODY는 BIW(무도장 강판), PAINT는 프라이머에서 클리어코트로 바뀌고, TRIM은 유리·내장·휠이 조립되며, INSP·출하는 완성차입니다. 도장색과 차종은 VIN 해시로 고정됩니다(`VehicleAppearance`). |
| 상태 표현 | NG 차량은 빨간 경광등과 결함 코드, 미매핑은 반투명 회색, STALE은 흐리게 표시합니다. 선택하면 링이 표시됩니다. |
| 공장 | 철골 기둥과 트러스, 외벽(위쪽은 잘라낸 컷어웨이), 바닥 도장선, 안전 펜스, 차체 공정 용접 셀, 유리 도장 부스, 의장 랙과 작업자, 검사 터널과 수리 베이, 출하 야드와 주차 차량, 잔디와 도로입니다. |
| 설비 애니메이션 | 산업용 로봇(용접 스파크, 도장 미스트), 작업자, AGV 셔틀이 설비 상태(RUN/STOP/ALARM)와 공정 내 차량 유무에 따라 움직입니다. |
| 렌더링 | Linear 색공간, 4096 그림자 4 캐스케이드, SSAO, ACES 톤매핑, Bloom, 비네트, 절차적 스카이박스와 반사 프로브, 거리 안개를 사용합니다. 라벨은 깊이 테스트를 하는 전용 셰이더(`SmartFactory/WorldText`)로 그려 벽 뒤에서는 가려집니다. |
| 품질 단계 | Windows는 `TwinURP-High`, WebGL은 `TwinURP-Web`(그림자 2048·2 캐스케이드, SSAO 없음)을 씁니다. |

### 렌더 설정
- 빌드(`TwinBuild`)할 때 `TwinRenderSetup`이 URP 에셋, 렌더러, 머티리얼(`Assets/Resources/TwinMaterials`)을 만들거나 갱신하고 대상 플랫폼에 맞는 파이프라인을 지정합니다.
- 에디터에서는 메뉴 **SmartFactory > Setup Realistic Rendering** 으로 직접 적용합니다. 배치 모드: `-executeMethod SmartFactory.Twin.Editor.TwinRenderSetup.Setup`.

### 실행 인자
| 인자 | 동작 |
|---|---|
| `-twinVisual realistic` (기본) | 실사 모드 |
| `-twinVisual simple` | 프리미티브 모드(운영 HMI처럼 상태 위주로 볼 때) |
| `-twinCapture <폴더>` | 45초 워밍업 뒤 카메라 프리셋 8개를 PNG로 저장하고 종료합니다. |
| `-twinTour <초>` | 지정한 시간만큼 워밍업한 뒤 전경, 차체, 도장, 의장, 검사·수리, 출하 야드, HUD를 차례로 비추는 30초 카메라 투어를 재생합니다. 시연 영상 녹화용입니다. |

```
FactoryTwin.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -twinCapture C:\shots
```

## 주요 기능
| 기능 | 내용 |
|---|---|
| 공장 맵 | BODY, PAINT, TRIM, INSP 구역 바닥, 경계선, 구역명, 컨베이어 레일, REPAIR 분기선. 좌표와 설비 위치는 core-api 마이그레이션 SQL과 동일합니다(테스트로 대조). |
| 상태 동기화 | 스냅샷 + 순번(seq) 델타 방식입니다. 시작 시 `GET /api/twin/snapshot`으로 전체 상태를 받고 `/topic/twin/delta`를 순서대로 적용합니다. 순번이 끊기면 `GET /api/twin/delta?from=`으로 메우고, 이력이 만료(410)되면 스냅샷부터 다시 받습니다. 트윈 API가 없는 서버(404)에서는 기존 4개 토픽으로 동작합니다. |
| 데이터 품질 | 값마다 원천 시각과 품질(GOOD/UNCERTAIN)을 유지합니다. 일정 시간 갱신이 없는 차량·설비는 STALE로 표시(차량은 흐리게, 설비는 보라색 램프)하고 HUD에 개수를 보여줍니다. |
| 차량 | 실사 모드는 공정 단계별 차체(위 "실사 모드"), Simple 모드는 프리미티브 차체입니다. VIN 라벨을 달고, 검사 NG는 경광등과 결함코드, 태그 미매핑은 회색으로 표시합니다. 위치 사이는 부드럽게 보간하되, 매 프레임 모든 차량의 다음 위치를 한 번에 조정해 차량 중심 간격이 6m(차체 최대 4.75m) 미만으로 좁혀지는 이동은 막습니다(`VehicleSpacing`). 막힌 차량은 앞차가 비킬 때까지 기다리고, STALE 차량은 막지 않으며, 12초 넘게 막히면 교착 방지를 위해 풀어 줍니다. |
| 설비 | 설비 좌표마다 스택 램프를 둡니다. RUN 초록, STOP 회색, ALARM 빨강 점멸이며 생산 카운터와 OEE(가동률 × 성능 × 품질)를 표시합니다. 클릭하면 선택 링이 표시되고 명령 대상이 됩니다. |
| 타임라인 | 수신한 이벤트를 메모리에 기록합니다. 하단 바에서 일시정지, 1·2·5·10배속 재생, 슬라이더로 과거 시점을 되돌려 볼 수 있습니다. 재생이 끝에 도달하면 자동으로 LIVE로 돌아갑니다. |
| 라인 분석 | 처리량(JPH), 평균 리드타임, 직행률, 최근 10분 NG율, 최다 결함, 공정별 체류시간을 실시간으로 계산하고 병목 공정을 표시합니다. |
| 원인 진단 | 선택한 설비(또는 최근 알람 설비)에 대해 자기 알람, 상류 공정 정지, 하류 정체, 품질 급증을 근거와 점수로 순위화합니다. |
| What-if | 현재 라인 실측으로 기준선을 만들고, 도착 간격, 검사 사이클, NG율, 공정 버퍼를 바꿔 4시간 구간을 이산사건 시뮬레이션(시드 고정, 재작업·수리 포함)으로 돌립니다. 처리량, 리드타임, WIP, 병목, 가동률을 기준선과 비교합니다. |
| 체류 히트맵 | 차량 체류 위치를 반감기 2분으로 누적해 바닥에 색으로 겹쳐 표시합니다. |
| 설비 명령 | HUD에서 선택 설비에 경광등 ON/OFF를 요청하고, 다른 ADMIN 사용자가 승인하거나 반려합니다(2인 승인, 요청자 본인 승인 불가). 서버가 인터록을 확인한 뒤 PLC 명령을 발행합니다. |
| HUD | 연결·동기화 상태, Auto/Live/Demo 전환, 구역별 차량 수, OK/NG/NG율, 수리 대기, 설비 목록, 알람, 품질 KPI, 인사이트 탭, 명령 패널, 선택 차량 상세를 보여줍니다. |
| REST | HUD에서 로그인하면 JWT를 발급받고 트윈 스냅샷·델타, 설비 상태, 품질 KPI(30초 주기), 명령 이력을 가져옵니다. |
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
| 좌클릭 | 차량 또는 설비 선택 |
| 우클릭 드래그 / Q·E | 회전 |
| 휠 클릭 드래그 / WASD·방향키 | 이동 |
| 휠 | 확대/축소 |
| 1 / 2 / 3 | 전경 / 탑뷰 / 검사·수리 구역 |
| F | 선택 차량 따라가기 |
| Space | 타임라인 재생/일시정지 |
| Esc | 선택 해제 |
| H | HUD 숨기기 |

HUD 입력란에 입력 중일 때는 단축키가 동작하지 않습니다.

### 설비 명령 (2인 승인)
1. 설비를 클릭해 선택하고 사유를 입력한 뒤 **램프 ON/OFF 요청**을 누릅니다(PENDING, 300초 안에 승인되지 않으면 EXPIRED).
2. 요청자가 아닌 ADMIN 계정으로 로그인한 트윈(또는 REST)에서 명령 목록의 **승인**/**반려**를 누릅니다.
3. 승인 시 서버가 설비 데이터 인터록(상태 미수신, 품질 불량, 30초 초과 STALE)을 확인하고 PLC 명령을 발행합니다. 결과(EXECUTED, FAILED, REJECTED, EXPIRED)는 델타로 모든 트윈에 반영됩니다.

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
    TwinState.cs       차량, 설비, 알람, 검사 집계 상태 + 원천 시각·품질·STALE + 변경 이벤트
    TwinSync.cs        스냅샷/델타 적용 어댑터, seq 순서 보장·갭 감지 시퀀서
    TwinTimeline.cs    이벤트 기록, 리플레이(배속, 탐색, 끝에서 LIVE 복귀)
    LineAnalytics.cs   JPH, 리드타임, 직행률, 체류시간, 병목, OEE
    RootCauseAnalyzer.cs  설비 이상 원인 가설 순위화
    WhatIfSimulator.cs    공정 사이클·대수 변경 시나리오 비교
    HeatmapGrid.cs     반감기 누적 체류 격자
    DemoFeed.cs        오프라인 시나리오 (고정 0.1초 스텝, 시드 고정이라 결정적)
    TwinOptions.cs     실행 인자, ws → http 주소 변환, 표현 모드, 캡처 폴더
    VehicleAppearance.cs  공정 → 조립 단계, VIN → 도장색·차종
    TrackPath.cs       컨베이어 경로 보간
    VehicleSpacing.cs  차량 최소 간격 유지(겹침 방지)
  Scripts/Runtime/   SmartFactory.Twin (MonoBehaviour)
    MeshKit.cs / CarMeshFactory.cs  절차적 메시 (차체 단면 로프트, 휠, 유리)
    TwinMaterials.cs / TwinTextures.cs / CarLook.cs / SceneryLook.cs  URP 머티리얼, 절차적 텍스처
    FactoryScenery.cs  실사 공장 (건물, 셀, 부스, 랙, 야드, 라벨)
    TwinRobot.cs / TwinWorker.cs / TwinShuttle.cs / StationActivity.cs  설비·작업자 애니메이션
    TwinAtmosphere.cs  조명, 스카이박스, 반사 프로브, 포스트 프로세싱
    TwinCapture.cs     자동 스크린샷
    FactoryTwin.cs     데이터 소스 전환, 동기화 펌프, 타임라인, 분석, 마커 갱신, 선택, REST 연동
    StompClient.cs     NativeWebSocket 위 STOMP 클라이언트 (자동 재연결, 하트비트)
    TwinRestClient.cs  JWT 로그인, 트윈 스냅샷·델타, 설비 상태, KPI, 명령 요청·승인·반려 (UnityWebRequest)
    FactoryBuilder.cs  공장 지오메트리 절차적 생성
    HeatmapOverlay.cs  체류 히트맵 텍스처 오버레이
    VehicleMarker.cs / EquipmentMarker.cs / CameraRig.cs / TwinHud.cs / TwinInput.cs ...
  Editor/            SmartFactory.Twin.Editor (씬 생성, 배치 빌드, URP 렌더 설정)
  Resources/Shaders/TwinWorldText.shader  깊이 테스트 월드 텍스트
  Resources/TwinMaterials/, Settings/      TwinRenderSetup이 생성하는 머티리얼·URP 에셋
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
- 스냅샷/델타 적용, seq 갭 감지와 catch-up, 중복·역순 프레임 무시, STALE 판정, 차량 최소 간격(합류·추종 시 겹침 방지)
- 타임라인 리플레이(배속, 탐색, LIVE 복귀), 라인 분석·OEE, 원인 진단, What-if, 히트맵 감쇠
- 차량 외관(공정 → 조립 단계, VIN별 도장색·차종 고정), 컨베이어 경로 보간, `-twinVisual`·`-twinCapture`·`-twinTour` 인자 파싱

## 한계
- WebGL 빌드는 실제로 실행하지 않았습니다(위 검증 범위 참고). 이 환경의 Unity에는 WebGL 모듈이 없어 `BuildWebGL`이 `build target was unsupported`로 실패합니다. WebGL용 URP 에셋(`TwinURP-Web`)과 월드 텍스트 셰이더의 WebGL 동작은 검증하지 않았습니다.
- 실사 모드의 차량·설비·건물은 코드로 만든 근사 모델입니다. CAD 기반 정밀 모델이 필요하면 FBX로 교체해야 합니다(`CarMeshFactory`, `FactoryScenery`). 내부가 보이도록 지붕은 열어 두었습니다.
- 로봇과 작업자 동작은 시각 연출이며 실제 설비 궤적이나 PLC 신호를 반영하지 않습니다(상태와 차량 유무만 반영).
- Windows에서 Unity Mono의 DNS 조회는 호스트명 등에 한글(비ASCII)이 있으면 `Illegal byte sequence`로 실패합니다(WebSocket 오류: `Unable to connect to the remote server`). 그래서 `localhost`는 `127.0.0.1`로 바꿔 접속합니다(`TwinOptions.SocketUrl`). 원격 서버에 연결할 때도 같은 오류가 나면 `-twinServer`에 IP 주소를 지정합니다.
- 모든 머티리얼은 URP Lit 기반입니다(`TwinMaterials`). 새 프리미티브를 만들 때 기본 Standard 머티리얼을 그대로 두면 URP 플레이어에서 보이지 않으므로 반드시 `TwinMaterials`의 머티리얼을 지정해야 합니다.
- WebGL 빌드에서는 OS 폰트를 쓸 수 없어 한글 라벨이 깨질 수 있습니다. 필요하면 한글 TTF를 `Assets/Resources`에 넣고 `TwinVisuals`에서 불러와야 합니다.
