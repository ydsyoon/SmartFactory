# 실행 화면 (스크린샷·시연 영상)

루트 [README](../../README.md)에서 참조하는 이미지입니다.

| 파일 | 화면 | 상태 |
|---|---|---|
| `01-web-dashboard.png` | 웹 대시보드 전체 (로그인 후 WebSocket 연결) | 캡처 완료 |
| `02-vehicle-tracking.png` | 공장 맵 - 차량 이동·실시간 위치추적 | 캡처 완료 |
| `03-mes-production-quality.png` | 설비 상태, 실시간 알람, 검사 판정, 공정실적·KPI (MES 생산·품질) | 캡처 완료 |
| `04-unity-digital-twin.png` | Unity 3D 디지털 트윈 - 공장 전경 (LIVE) | 캡처 완료 |
| `04b-unity-twin-paint-zone.png` | Unity 3D 디지털 트윈 - 도장 구역 확대, 선택 차량 추적 | 캡처 완료 |
| `04c-unity-twin-inspection-ng.png` | Unity 3D 디지털 트윈 - 검사 NG 차량 수리 구역 우회 | 캡처 완료 |
| `05-grafana-monitoring.png` | Grafana SmartFactory Overview | 캡처 완료 |
| `demo.mp4` | 시연 영상 (43초) | 녹화 완료 |

## 캡처 환경 (01·02·03·05)
- 로컬에서 `scripts\init-env.ps1` → `docker compose up -d` → `scripts\start-all.ps1 -WithSimulator`로 전체 스택을 띄웠습니다.
- 차량이 라인에 고르게 보이도록 시뮬레이터를 `--app.simulator.vehicle-count=30 --app.simulator.vehicle-gap=25`로 실행했습니다.
- 헤드리스 Chromium(Playwright, 1500px 폭)으로 `http://localhost:8080/`에서 `admin`으로 로그인하고 약 40초 동안 실시간 데이터를 받은 뒤 캡처했습니다. Grafana는 `http://localhost:3000`의 SmartFactory Overview 대시보드를 캡처했습니다.
- 화면의 값(VIN, 시각, KPI)은 모두 시뮬레이터가 만든 데이터입니다.

## 캡처 환경 (04·04b·04c·demo)
- 백엔드 스택과 시뮬레이터를 위와 같이 실행한 상태에서 Unity Windows 플레이어 빌드를 LIVE 모드로 실행해 직접 캡처·녹화했습니다.
  `FactoryTwin.exe -twinMode live -twinUser admin -twinPassword <APP_ADMIN_PASSWORD>`
- 다시 캡처할 때는 같은 파일명으로 덮어쓰면 됩니다. (Windows: `Win+Shift+S` 캡처, `Win+Alt+R` 녹화)
- GitHub README는 저장소 안의 MP4를 바로 재생하지 않으므로, 루트 README는 PR 코멘트에 첨부해 얻은 `user-attachments` URL로 영상을 표시하고 원본은 `demo.mp4`로 함께 보관합니다. 영상을 바꾸면 새 MP4를 이슈/PR에 첨부해 URL을 다시 받아 README에 반영하세요.
