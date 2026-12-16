# 실행 화면 (스크린샷·시연 영상)

루트 [README](../../README.md)에서 참조하는 이미지입니다.

| 파일 | 화면 | 상태 |
|---|---|---|
| `01-console-overview.png` | React 운영 콘솔 - 공장 현황 (KPI, 공장 맵, 설비 상태, 알람, 검사 판정) | 캡처 완료 |
| `02-console-tracking.png` | React 운영 콘솔 - 차량 위치추적 (검사 NG 차량 선택, 시점 재생) | 캡처 완료 |
| `03-console-mes.png` | React 운영 콘솔 - MES 생산 (체류시간, 작업지시, 공정실적, YARD) | 캡처 완료 |
| `03b-console-quality.png` | React 운영 콘솔 - 품질 (NG율·직행률, 결함코드 파레토, 실시간 판정) | 캡처 완료 |
| `03c-console-interfaces.png` | React 운영 콘솔 - 인터페이스 관제 (연계 흐름, 연계 이력) | 캡처 완료 |
| `04-unity-digital-twin.png` | Unity 3D 디지털 트윈 - 공장 전경과 라인 분석 (LIVE, 실사) | 캡처 완료 |
| `04b-unity-twin-heatmap.png` | Unity 3D 디지털 트윈 - 라인 체류 히트맵 | 캡처 완료 |
| `04c-unity-twin-inspection-ng.png` | Unity 3D 디지털 트윈 - 원인 진단, 검사 NG 차량 수리 리프트로 하강 | 캡처 완료 |
| `04d-unity-twin-whatif.png` | Unity 3D 디지털 트윈 - What-if 시뮬레이션 (LIVE 기준선 대비 시나리오) | 캡처 완료 |
| `05-grafana-monitoring.png` | Grafana SmartFactory Overview (16개 패널 전체, 최근 15분) | 캡처 완료 |
| `demo.mp4` | Unity 3D 디지털 트윈 시연 영상 (30초, 1920×1080, 30fps, 다시점 카메라 투어) | 녹화 완료 |

## 캡처 환경 (01·02·03·03b·03c)
- 로컬에서 `scripts\init-env.ps1` → `docker compose up -d` → `scripts\start-all.ps1 -WithSimulator`로 전체 스택을 띄우고, `frontend`에서 `npm run dev`로 React 운영 콘솔을 실연동(LIVE) 모드로 실행했습니다.
- 차량이 라인에 고르게 보이도록 시뮬레이터를 `APP_SIMULATOR_VEHICLECOUNT=30`, `APP_SIMULATOR_VEHICLEGAP=25` 환경변수로 실행했습니다. 시뮬레이터는 라인을 통과한 차량 수만큼 새 차량을 계속 투입합니다.
- 헤드리스 Chromium(Playwright, 1600×1000)으로 `http://localhost:3100/`에서 `admin`으로 로그인한 뒤 화면별로 실시간 데이터를 받고 캡처했습니다. 상단 연결 상태가 `실시간`(WebSocket)인 것을 확인했고, Next.js 개발 표시는 숨겼습니다.
- 공장 현황과 차량 위치추적은 검사 NG 차량이 수리 구역에 들어올 때까지 기다렸다가 캡처했고, 위치추적은 목록에서 `▲NG` 차량을 선택했습니다.
- 화면의 값(VIN, 시각, KPI, 알람)은 모두 시뮬레이터가 만든 데이터입니다. 알람 폭주 배너는 시뮬레이터가 계속 만드는 태그 과열·설비 알람이 미확인으로 쌓여 표시된 실제 상태입니다.

## 캡처 환경 (05)
- 위와 같은 스택을 15분 이상 띄워 둔 뒤 Grafana(`http://localhost:3000`)의 SmartFactory Overview 대시보드를 kiosk 모드, `Last 15 minutes`로 열어 헤드리스 Chromium(1600px 폭)으로 16개 패널 전체를 캡처했습니다. 서비스를 재기동한 직후에는 15분 창에 중단 구간이 남으므로 충분히 기다린 뒤 캡처합니다.
- 서비스별 패널(HTTP 요청·p95, Hikari, JVM Heap)은 각 서비스가 `management.metrics.tags.application`으로 붙이는 `application` 라벨을, HTTP p95는 `management.metrics.distribution.percentiles-histogram.http.server.requests`로 노출하는 히스토그램 버킷을 사용합니다.

## 캡처 환경 (04·04b·04c·04d·demo)
- 위와 같은 백엔드 스택과 시뮬레이터(`APP_SIMULATOR_VEHICLECOUNT=30`, `APP_SIMULATOR_VEHICLEGAP=25`)를 띄우고, Unity Windows 플레이어 빌드를 1920×1080 창 모드, 실사 시각화, LIVE 모드로 실행했습니다. HUD 지표가 채워지도록 접속 후 약 75초 기다린 뒤 캡처했습니다.
  `FactoryTwin.exe -twinMode live -twinUser admin -twinPassword <APP_ADMIN_PASSWORD> -twinView <x,y,z,yaw,pitch,distance> -screen-fullscreen 0 -screen-width 1920 -screen-height 1080`
- 지붕 트러스에 가리지 않도록 `-twinView`로 카메라 높이 약 7m 이하의 실내 시점을 지정했습니다.
  - 04·04b: `315,0.5,-25,-40,11,28`
  - 04c: `345,0.5,-45,-20,10,34`
  - 04d: `290,0.5,-26,-35,9,40`
- demo는 `-twinView` 대신 `-twinTour 80`으로 실행했습니다. 80초 워밍업이 끝나면 전경 → 차체 → 도장 → 의장 → 검사·수리 → 출하 야드 → HUD 순서로 30초 카메라 투어를 재생하고, 플레이어 로그에 `[TwinTour] start <UTC>`를 남깁니다.
- HUD 탭(라인 분석, 원인 진단, What-if)과 체류 히트맵 체크박스를 조작하며 화면을 구성했습니다. What-if는 `현재 라인으로 기준선 갱신` 뒤 슬라이더를 바꾸고 `시뮬레이션 실행`을 눌렀습니다.
- 창이 가려져도 실시간 프레임을 받도록 ffmpeg의 `gfxcapture`(Windows.Graphics.Capture)로 캡처·녹화했습니다. `gdigrab`은 백그라운드 DirectX 창에서 이전 프레임을 반환하므로 쓰지 않습니다.
  - 스크린샷: `ffmpeg -init_hw_device d3d11va -filter_complex "gfxcapture=window_exe=FactoryTwin.exe:capture_cursor=0:max_framerate=30,hwdownload,format=bgra" -frames:v 1 04-unity-digital-twin.png`
  - 영상: 투어 시작 10여 초 전부터 같은 필터 뒤에 `,fps=30,format=yuv420p`를 붙여 `-t 46 -c:v libx264 -crf 18`로 녹화합니다. 이어서 로그의 투어 시작 시각과 녹화 시작 시각의 차이를 `-ss`에 넣어 `-t 30 -c:v libx264 -preset medium -crf 26 -movflags +faststart demo.mp4`로 잘라 냅니다.
- 다시 캡처할 때는 같은 파일명으로 덮어쓰면 됩니다.
- GitHub README는 저장소 안의 MP4를 바로 재생하지 않으므로, 루트 README는 PR에 첨부해 얻은 `user-attachments` URL로 영상을 표시하고 원본은 `demo.mp4`로 함께 보관합니다. 영상을 바꾸면 새 MP4를 이슈/PR에 첨부해 URL을 다시 받아 README에 반영하세요.

## 캡처 환경 (06a~06f, 실사 모드)
- 같은 백엔드 스택에 LIVE 모드로 접속해 Unity Windows 플레이어의 내장 자동 캡처를 사용했습니다. 45초 워밍업 뒤 카메라 프리셋별 PNG를 저장하고, 1280px JPG로 줄여 보관합니다.
  `FactoryTwin.exe -twinMode live -twinUser admin -twinPassword <APP_ADMIN_PASSWORD> -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -twinCapture <폴더>`
