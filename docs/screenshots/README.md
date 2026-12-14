# 실행 화면 (스크린샷·시연 영상)

루트 [README](../../README.md)에서 참조하는 이미지입니다.

| 파일 | 화면 | 상태 |
|---|---|---|
| `01-web-dashboard.png` | 웹 대시보드 전체 (로그인 후 WebSocket 연결) | 캡처 완료 |
| `02-vehicle-tracking.png` | 공장 맵 - 차량 이동·실시간 위치추적 | 캡처 완료 |
| `03-mes-production-quality.png` | 설비 상태, 실시간 알람, 검사 판정, 공정실적·KPI (MES 생산·품질) | 캡처 완료 |
| `04-unity-digital-twin.png` | Unity 3D 디지털 트윈 | **TODO (직접 캡처)** |
| `05-grafana-monitoring.png` | Grafana SmartFactory Overview | 캡처 완료 |
| `demo.gif` 또는 `demo.mp4` | 30초~1분 시연 영상 | **TODO (직접 녹화)** |

## 캡처 환경 (01·02·03·05)
- 로컬에서 `scripts\init-env.ps1` → `docker compose up -d` → `scripts\start-all.ps1 -WithSimulator`로 전체 스택을 띄웠습니다.
- 차량이 라인에 고르게 보이도록 시뮬레이터를 `--app.simulator.vehicle-count=30 --app.simulator.vehicle-gap=25`로 실행했습니다.
- 헤드리스 Chromium(Playwright, 1500px 폭)으로 `http://localhost:8080/`에서 `admin`으로 로그인하고 약 40초 동안 실시간 데이터를 받은 뒤 캡처했습니다. Grafana는 `http://localhost:3000`의 SmartFactory Overview 대시보드를 캡처했습니다.
- 화면의 값(VIN, 시각, KPI)은 모두 시뮬레이터가 만든 데이터입니다.

## TODO: 직접 추가해야 하는 항목
자동 캡처가 불가능해 이미지 자리만 마련했습니다. 가짜 이미지는 넣지 않았습니다.

### `04-unity-digital-twin.png`
1. 백엔드 스택과 시뮬레이터를 위와 같이 실행합니다.
2. Unity 2022.3에서 `unity-twin`을 열고 Play 하거나, Windows 빌드를 실행합니다.
   `FactoryTwin.exe -twinMode live -twinUser admin -twinPassword <APP_ADMIN_PASSWORD>`
3. HUD가 `LIVE`이고 차량·설비 램프·알람이 보이는 전경(단축키 `1`)에서 캡처합니다. (Windows: `Win+Shift+S`, 권장 1600×900 이상)
4. 이 폴더에 `04-unity-digital-twin.png`로 저장하고, 루트 README의 Unity 섹션 TODO 문구를 이미지 링크로 바꿉니다.

### 시연 영상 (30초~1분)
- 권장 흐름: 대시보드 로그인 → 차량이 BODY → INSP로 이동 → 검사 NG 차량이 REPAIR로 우회 → 설비 알람 → Unity 트윈 동일 장면 → Grafana.
- 도구: [ScreenToGif](https://www.screentogif.com/)(GIF), Windows `Win+Alt+R`(Xbox Game Bar, MP4) 또는 OBS Studio.
- GitHub README에 바로 재생되게 하려면 10MB 이하 `demo.gif`를 이 폴더에 두거나, MP4를 GitHub 이슈/PR 본문에 드래그해 얻은 `user-attachments` URL을 README에 붙입니다.
