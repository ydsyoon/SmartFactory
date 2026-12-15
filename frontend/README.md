# SmartFactory 운영 콘솔 (frontend)

스마트태그 차량 위치·생산·품질·설비·연계를 한 화면에서 관제하는 **차세대 React 콘솔**입니다.
기존 정적 대시보드(`backend/core-api/.../static/index.html`)를 대체하며, core-api 의 REST·STOMP 를 그대로 사용합니다.
기술 선택은 현대오토에버 프론트엔드 공고(React·TypeScript·Next.js App Router·Jotai/Redux·WebSocket/Polling·OpenLayers·Three.js/R3F·Jest/RTL·디자인 시스템·OAuth2)를 기준으로 했습니다.

## 실행

```powershell
cd frontend
npm install

# 1) 데모 모드: 백엔드 없이 내장 시뮬레이터로 동작 (계정 admin/demo, operator/demo)
$env:SF_MODE='demo'; npm run dev          # http://localhost:3100

# 2) 실연동 모드: core-api(:8080)·batch-monitor(:8082) 기동 후
copy .env.example .env.local              # 필요하면 주소 수정
npm run dev                               # core-api 계정(admin/operator)으로 로그인
```

core-api 는 브라우저 WebSocket Origin 을 제한합니다. 기본값에 `http://localhost:3100` 이 포함되어 있으며, 다른 주소로 띄우면 `WS_ALLOWED_ORIGINS` 에 추가하세요.

| 명령 | 내용 |
|---|---|
| `npm run typecheck` / `npm run lint` | TypeScript strict, ESLint(next core-web-vitals + React Compiler 규칙) |
| `npm test` | Jest + React Testing Library (도메인·실시간 엔진·BFF 규칙·데모 공장·컴포넌트) |
| `npm run build` → `npm run test:e2e` | Playwright E2E: 프로덕션 빌드를 데모 모드로 띄워 실제 브라우저로 검증 |

## 아키텍처

```mermaid
flowchart LR
    subgraph Browser["브라우저"]
        UI["화면(Client Components)"] --> J["Jotai 엔티티 atom"]
        ENG["RealtimeEngine<br/>프레임 병합·순번 검사"] --> J
        CM["ConnectionManager<br/>STOMP/SSE ↔ Polling 자동 전환"] --> ENG
        RQ["TanStack Query"]
    end
    subgraph Next["Next.js 서버(BFF)"]
        RSC["Server Components<br/>초기 스냅샷 SSR"]
        S["/api/session<br/>httpOnly 세션 쿠키"]
        P["/api/core/*<br/>허용 경로만 중계"]
        D["데모 공장 + /api/demo/stream(SSE)"]
        PX["proxy.ts 인증 게이트"]
    end
    CM -- "STOMP(/ws) · ws-ticket" --> API["core-api"]
    CM -- "데모: SSE" --> D
    RQ --> P --> API
    P -- "inspections/run" --> BAT["batch-monitor"]
    S --> API
```

- **BFF**: 로그인 시 core-api JWT 를 `httpOnly; SameSite=Strict` 쿠키로 보관하고, 브라우저는 `/api/core/*` 만 호출합니다. 허용 리소스 화이트리스트·경로 검증·쿼리 정제로 열린 프록시를 막습니다. 권한 검사는 항상 core-api 가 수행합니다.
- **실시간 엔진**: 위치·설비·태그 상태는 같은 키의 최신값만 남기고 화면 프레임(rAF)마다 한 번 반영합니다. 알람·검사 판정은 하나도 버리지 않고(alarmId 중복 제거), `seq` 누락 시 스냅샷을 다시 맞춥니다. 상단 바에 이벤트→화면 반영 지연(ms)과 초당 이벤트 수를 표시합니다.
- **장애 대응**: 주 전송(STOMP, 데모는 SSE)이 5초 안에 열리지 않으면 REST Polling 으로 전환하고, 주 전송이 복구되면 되돌아갑니다. 모든 위젯은 **데이터 나이**(LIVE/지연/끊김)를 표시하고 끊긴 값에는 해칭을 씌웁니다.
- **HMI(ISA-101)**: 정상은 무채색, 이상만 색. 상태는 색 + 모양(원/사각/삼각) + 글자로 표시해 색약 사용자도 구분할 수 있습니다. 주간/야간 테마.

## 화면

| 경로 | 내용 |
|---|---|
| `/` 공장 현황 | KPI(서버 스냅샷 SSR + 실시간), OpenLayers 2D 맵, 설비 램프, 최근 알람·판정 |
| `/tracking` | VIN 검색, 실시간 위치, **시점 재생**(최근 10분~6시간, 1~60배속), 체류 열지도, `?vin=` 공유 링크 |
| `/tags` | 태그-VIN 매핑/해제, 배터리·온도, **배터리 20% 도달 예측**(선형회귀), 교체 작업 목록, 관리자 태그 등록 |
| `/interfaces` | 리더→gateway→core→EAI→ERP / PLC 연계 흐름도와 장애 지점, 실패 패턴, 재전송·일괄 재전송 |
| `/mes` | 체류시간(평균·p95) 차트와 **병목 자동 강조**, 작업지시 진행률, 공정실적, YARD 출고 |
| `/quality` | NG율·직행률(전일 대비), 결함코드 파레토, 수리 대기·수동 수리, 판정 대체 입력 |
| `/equipment` | 설비 상태등, 생산 카운터, 최근 10분 상태 타임라인 |
| `/inspections` | 일일·주간 점검 결과, 이전 결과 대비 변화, 수동 실행(batch-monitor) |
| `/alarms` | ISA-18.2 우선순위, 보류(shelving), 폭주 감지, 원인별 묶음, 긴급 알람 음성 안내 |
| `/twin` | React Three Fiber 3D 트윈(설비 스택 램프, NG 경광등), 2D 맵과 선택 동기화 |
| `/wall` | 관제 벽: 패널 자동 순환, 번인 방지 화면 이동 |
| `/terminal` | 현장 단말: 큰 터치 버튼, **오프라인 판정 대기열**(복구 시 자동 전송, 업무 거부는 사유 표시) |

제어성 명령(재전송·출고·수리·매핑 해제·점검 실행)은 모두 2단계 확인(`ConfirmCommand`)을 거치고, 필요한 경우 사유를 입력합니다.

## 디렉터리

```text
src/
├─ app/                # App Router: (console) 화면, wall, terminal, login, api(BFF)
├─ api/                # 클라이언트 API(Zod 검증) + TanStack Query 훅
├─ domain/             # 스키마, 공장 레이아웃, KPI·예측·알람 규칙(순수 함수)
├─ realtime/           # 엔진, 연결 관리, 전송(STOMP/SSE/Polling), Jotai store
├─ design-system/      # HMI 컴포넌트, ConfirmCommand, DataTable, ECharts 래퍼
├─ factory-map/        # OpenLayers 2D 맵(미터 좌표계)
├─ twin3d/             # R3F 3D 트윈
├─ features/           # 화면별 컴포넌트
└─ server/             # BFF 설정·세션·프록시 규칙·데모 공장
```

## 설계 대비 범위

구현하지 않았거나 다르게 구현한 항목입니다.

- **모노레포 분리**: 앱이 하나라 `src/` 아래 모듈 경계로 나눴습니다(관제 벽·단말은 같은 앱의 경로). 앱이 늘어나면 `packages/*` 로 분리합니다.
- **SharedWorker**: 실시간 엔진은 메인 스레드에서 동작합니다(탭별 연결).
- **OIDC SSO·단기 WebSocket 티켓**: core-api 가 지원하지 않아, 세션 토큰을 `ws-ticket` 응답(no-store)으로 전달합니다.
- **AI 어시스턴트·다국어·다공장(tenant)·Storybook·Orval 코드 생성**: 백엔드 API 또는 OpenAPI 스펙이 먼저 필요해 제외했습니다(현재는 수기 Zod 스키마).
- **Unity WebGL 임베드**: WebGL 빌드가 없어 웹 3D(R3F)로 대체했습니다.
- **CI**: 저장소 표준인 GitHub Actions 에 `frontend` 잡을 추가했습니다(GitLab CI 아님).
