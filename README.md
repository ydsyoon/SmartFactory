# SmartFactory - 스마트태그 기반 차량 위치추적·생산추적 시스템

[![CI](https://github.com/ydsyoon/SmartFactory/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/ydsyoon/SmartFactory/actions/workflows/ci.yml)
![Java 21](https://img.shields.io/badge/Java-21-007396)
![Spring Boot 4.1](https://img.shields.io/badge/Spring%20Boot-4.1.3-6DB33F)
![Unity 2022.3](https://img.shields.io/badge/Unity-2022.3-000000)

> **개인 포트폴리오 프로젝트**이며, Claude Opus 등 AI 코딩 도구를 활용해 구현했습니다. 역할 구분은 [AI 활용 방식 및 프로젝트 범위](#7-ai-활용-방식-및-프로젝트-범위)를 참고하세요.

## 1. 프로젝트 소개
자동차 공장 라인에서 차량에 부착한 **스마트태그(RFID/UWB 리더)** 신호와 **PLC 설비 신호**를 수집해 차량 위치·공정 진행·검사 판정·설비 상태를 실시간으로 추적하는 시스템입니다.
스마트팩토리 시스템의 핵심 기술 스택(Java Spring, RDBMS 3종, RFID/Socket/PLC/EAI, MES, 모니터링, Unity)을 한 프로젝트에서 모두 다루는 것을 목표로 했습니다.

- 실제 장비 대신 **시뮬레이터**가 리더(TCP 전문), 작업자 검사 단말, PLC(Modbus TCP 슬레이브), 차량 이동을 재현합니다.
- 차량은 BODY → PAINT → TRIM → INSP 순으로 이동하고, 검사 NG 차량은 REPAIR를 거쳐 재검사합니다.
- 수집 데이터는 RabbitMQ를 거쳐 core-api가 처리하고, 웹 대시보드와 Unity 3D 디지털 트윈에 WebSocket(STOMP)으로 실시간 표시됩니다.
- ERP 연계(EAI), 일일·주간 점검 배치, Prometheus/Grafana 모니터링과 알람까지 포함합니다.

## 2. React 운영 콘솔 실행 화면
로컬에서 전체 스택과 시뮬레이터를 실행하고, [React 운영 콘솔](frontend/README.md)을 core-api에 실연동(LIVE)해 헤드리스 브라우저로 캡처한 실제 화면입니다(캡처 방법: [docs/screenshots](docs/screenshots/README.md)).

**공장 현황** - 라인 내 차량·설비 이상·미확인 알람·NG율·직행률 KPI, 공장 맵(NG 차량은 빨간 삼각형으로 REPAIR 구역 우회), 설비 상태, 최근 알람, 실시간 검사 판정
![React 운영 콘솔 - 공장 현황](docs/screenshots/01-console-overview.png)

**차량 위치추적** - 라인 차량 목록과 실시간 위치, 선택 차량(검사 NG로 수리 구역 이동) 상세, 시점 재생(Time-travel)
![React 운영 콘솔 - 차량 위치추적](docs/screenshots/02-console-tracking.png)

**MES 생산** - 공정별 체류시간(평균·p95)과 병목 강조, 작업지시 진행률, 공정실적(In/Out), 출고 대기 YARD 재고
![React 운영 콘솔 - MES 생산](docs/screenshots/03-console-mes.png)

**품질** - 검사 수·NG율·직행률(전일 대비), 결함코드 파레토, 결함 목록, 실시간 판정, 판정 대체 입력
![React 운영 콘솔 - 품질](docs/screenshots/03b-console-quality.png)

**인터페이스 관제** - 리더 → tag-gateway → core-api → eai-hub → ERP / PLC → plc-connector 연계 흐름 상태, 연계 이력, 실패 건 재전송
![React 운영 콘솔 - 인터페이스 관제](docs/screenshots/03c-console-interfaces.png)

**Grafana 모니터링** - SmartFactory Overview 대시보드 16개 패널 전체: 서비스 UP, 태그 처리 TPS, PLC 읽기 오류, EAI DLQ, 게이트웨이 수신 전문, 서비스별 HTTP 요청·p95 응답시간, Hikari 커넥션, RabbitMQ 큐 적체, JVM Heap, ERP 송신 결과, 공정별 체류시간 p95, 검사 판정·NG율, 발생 중 알람
![Grafana 모니터링](docs/screenshots/05-grafana-monitoring.png)

## 3. Unity 3D 디지털 트윈 실행 화면
Windows 플레이어 빌드(1920×1080)를 실사 시각화로 띄우고, 백엔드 스택·시뮬레이터에 LIVE 모드(JWT 로그인, 스냅샷 + seq 델타 동기화)로 접속해 캡처한 화면입니다. 차량은 차간 간격을 유지하며 겹치지 않고, 검사 NG 차량은 리프트 기둥을 피해 일방향 수리 루프(하강 → 수리 → 상승 → 라인 복귀)로 이동한 뒤 라인 차량에 양보하며 재합류합니다.

**시연 영상 (30초)** - LIVE 모드 실사 화면에서 공장 전경을 보여 준 뒤 차체 용접 로봇, 도장 부스, 의장 라인, 검사 게이트, 출하 야드를 시점을 바꿔 가며 보여 주고, 마지막에 라인 성과·품질 KPI·알람 HUD를 띄웁니다.

https://github.com/user-attachments/assets/b8903ca8-bd77-4144-a96d-145d83e4feaa

> 영상이 재생되지 않으면 [docs/screenshots/demo.mp4](docs/screenshots/demo.mp4)를 내려받아 확인하세요.

**공장 전경과 라인 분석** - 차체·도장·의장·검사·수리 구역의 차량 위치, 설비 RUN/STOP/ALARM/STALE 램프, 품질 KPI, 라인 처리량(JPH)·병목 구역, 2인 승인 설비 명령 패널, 타임라인
![Unity 3D 디지털 트윈 - 공장 전경과 라인 분석](docs/screenshots/04-unity-digital-twin.png)

**체류 히트맵** - 최근 2분간 차량이 오래 머문 라인 구간을 바닥 글로우(보라 → 주황)로 표시
![Unity 3D 디지털 트윈 - 체류 히트맵](docs/screenshots/04b-unity-twin-heatmap.png)

**원인 진단과 검사 NG** - 최근 알람 설비의 정지 원인을 BLOCKED·SELF 등의 점수로 진단하고, 검사 게이트를 나온 NG 차량이 빨간 수리 리프트 쪽으로 하강
![Unity 3D 디지털 트윈 - 원인 진단과 검사 NG](docs/screenshots/04c-unity-twin-inspection-ng.png)

**What-if 시뮬레이션** - 현재 LIVE 라인으로 기준선을 잡고 검사 사이클(41.6초→9.8초)·공정 버퍼(2→3)를 바꿨을 때 처리량·리드타임·WIP·병목(Z-TRIM 유지)을 이산사건 시뮬레이션으로 비교
![Unity 3D 디지털 트윈 - What-if 시뮬레이션](docs/screenshots/04d-unity-twin-whatif.png)

[unity-twin](unity-twin/README.md)은 씬·프리팹 없이 공장 전체를 코드로 생성하는 Unity 2022.3 프로젝트입니다. core-api의 트윈 동기화 API(스냅샷 + seq 델타, 갭 catch-up, 410 재동기화)에 JWT로 접속해 차량, 설비 램프·OEE·STALE, 알람, 구역별 집계를 3D로 표시합니다. 타임라인 리플레이, 라인 분석·병목, 원인 진단, What-if 이산사건 시뮬레이션, 체류 히트맵, 2인 승인 설비 명령을 제공하고, 서버가 없으면 내장 데모 시나리오로 자동 전환됩니다. Windows 플레이어 빌드와 LIVE 델타 동기화를 실제로 확인했습니다.

## 4. 전체 시스템 아키텍처

```mermaid
flowchart LR
    subgraph FIELD["현장 (시뮬레이터 backend/simulator)"]
        RD["스마트태그 리더 x4<br/>TCP 전문 TR/HB/TS"]
        PDA["작업자 검사 단말<br/>JD 전문 (OK/NG)"]
        PLC["PLC Modbus TCP 슬레이브<br/>:5020"]
    end

    subgraph EDGE["수집 계층"]
        TG["tag-gateway :8084<br/>Netty TCP :9000<br/>중복 제거·전문 디코딩"]
        PC["plc-connector :8083<br/>PLC4X 폴링·레지스터 쓰기"]
    end

    MQ[("RabbitMQ<br/>이벤트 큐·DLQ")]

    subgraph CORE["업무 계층"]
        API["core-api :8080<br/>위치·공정·검사 처리<br/>mes-lite(MES)·Outbox<br/>REST(JWT)·STOMP /ws"]
        EAI["eai-hub :8081<br/>Spring Integration<br/>ERP 송신(재시도/DLQ)·XML 아카이브<br/>작업지시 인바운드(X-API-KEY)"]
        BAT["batch-monitor :8082<br/>Spring Batch + Quartz<br/>일일·주간 점검, 파티션 생성"]
    end

    ERP["Mock ERP<br/>(eai-hub 내장)"]

    subgraph DB["RDBMS 3종"]
        PG[("PostgreSQL<br/>tag_db: 태그·위치 이력")]
        MY[("MySQL<br/>mes_db: 작업지시·실적·품질")]
        MA[("MariaDB<br/>ops_db: 알람·점검·I/F 로그")]
    end

    subgraph MON["모니터링"]
        PROM["Prometheus :9090"]
        AM["Alertmanager :9093"]
        GF["Grafana :3000"]
    end

    subgraph UI["클라이언트"]
        CON["React 운영 콘솔 :3100<br/>(Next.js BFF)"]
        WEB["웹 대시보드<br/>(core-api static)"]
        UNITY["Unity 3D 디지털 트윈"]
    end

    RD -- TCP --> TG
    PDA -- TCP --> TG
    PC -- "Modbus 폴링 / 경광등 40010 쓰기" --> PLC
    TG -- "태그·검사 이벤트" --> MQ
    PC -- "설비 상태 이벤트" --> MQ
    MQ -- "구독" --> API
    API -- "PLC 제어 명령" --> MQ
    MQ -- "제어 명령" --> PC
    API -- "Outbox → 실적 이벤트" --> MQ
    MQ -- "ERP 송신 큐" --> EAI
    EAI -- "실적 XML (HTTP)" --> ERP
    ERP -- "작업지시 XML push" --> EAI
    EAI -- "작업지시 수신 이벤트" --> MQ
    API --> PG & MY & MA
    EAI --> MA
    BAT --> MA & PG
    WEB & UNITY -- "REST(JWT) + STOMP(JWT)" --> API
    CON -- "BFF REST + STOMP(JWT)" --> API
    PROM -. "메트릭 수집 /actuator/prometheus" .-> CORE
    PROM -.-> EDGE
    PROM -. "rabbitmq:15692" .-> MQ
    PROM -- "알람 규칙" --> AM
    AM -- "webhook(Bearer 토큰)" --> API
    GF -- "쿼리" --> PROM
```

데이터 흐름 요약
1. 리더·단말 전문은 tag-gateway가, PLC 신호는 plc-connector가 받아 표준 이벤트로 바꿔 RabbitMQ에 발행합니다.
2. core-api가 이벤트를 소비해 차량 위치·공정 진입/완료·검사 판정·설비 상태를 DB에 저장하고 STOMP 토픽(`/topic/locations·equipments·inspections·alarms`)으로 브로드캐스트합니다.
3. 검사 NG면 수리 지시와 함께 PLC 경광등 제어 명령을 MQ로 보내고, 실적은 Outbox를 통해 eai-hub → ERP로 송신합니다.
4. Prometheus 알람은 Alertmanager → core-api webhook으로 들어와 대시보드 알람에 표시됩니다.

상세 설계: [문서/설계문서.md](문서/설계문서.md)

## 5. 주요 구현 기능
| 모듈 | 역할 |
|---|---|
| `backend/common` | 이벤트 DTO, MQ 이름, 리더/단말 전문 코덱(TR/HB/JD/TS), 시크릿 검증(`Secrets`) |
| `backend/tag-gateway` | Netty TCP 서버: 리더 전문·태그 센서(배터리·온도)·작업자 단말 검사 판정 수신, 중복 제거, MQ 발행 |
| `backend/plc-connector` | PLC4X Modbus TCP 폴링 → 설비 상태 이벤트, MES 제어 명령 → 레지스터 쓰기(검사 NG 경광등 40010) |
| `backend/core-api` | 태그·위치·공정·검사 판정 처리, REST(JWT), WebSocket(STOMP, JWT 인증), 웹 대시보드, Alertmanager webhook, Flyway(DB 3종) |
| `backend/mes-lite` | 작업지시, 공정실적, 검사 NG·결함·수리·재검사, 재고·출고, KPI (JPA/MySQL) |
| `backend/eai-hub` | Spring Integration: XML 파일 아카이브, ERP 송신(재시도/DLQ), ERP 작업지시 XML 인바운드 수신(API Key), Mock ERP |
| `backend/batch-monitor` | Spring Batch + Quartz 일일·주간 점검, 파티션 생성 |
| `backend/simulator` | 리더·검사 단말(Netty 클라이언트), PLC(Modbus 슬레이브), 차량 이동(NG 시 수리 우회) 시뮬레이션 |
| `unity-twin` | Unity 3D 디지털트윈(스냅샷+델타 동기화, 데이터 품질·STALE, 타임라인 리플레이, 라인 분석·OEE, 원인 진단, What-if, 히트맵, 2인 승인 명령, 오프라인 데모 / Core 테스트 81개, Unity 2022.3 Windows 빌드·LIVE 실행 확인) |
| `frontend` | React 19 + Next.js 운영 콘솔: BFF(httpOnly 세션), 실시간 엔진(프레임 병합·STOMP↔Polling 자동 전환·데이터 나이), OpenLayers 2D 맵·시점 재생, R3F 3D 트윈, 태그 배터리 예측, 인터페이스 관제, ISA-18.2 알람 센터, 관제 벽·현장 단말(오프라인 대기열), 백엔드 없이 도는 데모 모드 ([frontend/README](frontend/README.md)) |
| `infra` | Docker Compose, Prometheus 알람 규칙, Alertmanager, Grafana 대시보드 |

핵심 포인트
- **실시간 위치추적**: 리더 좌표 → 구역 판정 → 공정 진입/완료 자동 기록, 웹·Unity 동시 표시
- **품질 루프**: 검사 NG → 결함 등록 → 수리(REPAIR) → 재검사 → 직행률·NG율 KPI
- **설비 연동**: Modbus 폴링과 역방향 제어(경광등) 양방향
- **신뢰성**: MQ DLQ, Outbox, ERP 송신 재시도, 인바운드 XML 검증
- **운영**: 점검 배치, Prometheus 알람 → 업무 알람 통합, Grafana 대시보드
- **보안**: JWT(REST·STOMP), WebSocket Origin 제한, 시크릿 기본값 없음(fail-fast), 인프라 포트 로컬 바인딩

## 6. 기술 스택
| 분야 | 기술 |
|---|---|
| 언어·프레임워크 | Java 21, Spring Boot 4.1.3, Spring Security(OAuth2 Resource Server/JWT), Spring WebSocket(STOMP), Spring Data JPA, Spring Integration, Spring Batch, Quartz |
| 통신·연동 | Netty(TCP 전문), Apache PLC4X(Modbus TCP), RabbitMQ(AMQP), XML(EAI) |
| 데이터베이스 | PostgreSQL, MySQL, MariaDB, Flyway |
| 모니터링 | Micrometer, Prometheus, Alertmanager, Grafana |
| 프론트·3D | React 19, Next.js 16(App Router, BFF), TypeScript, Jotai, TanStack Query, Zustand, STOMP.js, OpenLayers, React Three Fiber, ECharts, Tailwind CSS 4, Radix UI, Zod / 기존 HTML/JS 대시보드, Unity 2022.3(C#, NativeWebSocket) |
| 빌드·테스트 | Gradle 8.14.3, JUnit 5, Testcontainers, xUnit(.NET), Jest + React Testing Library, Playwright, GitHub Actions |
| 인프라 | Docker Compose, PowerShell 실행 스크립트 |

## 7. AI 활용 방식 및 프로젝트 범위
이 저장소는 **개인 포트폴리오 프로젝트**입니다. 상용 서비스나 회사 업무 산출물이 아니며, 실제 공장 장비 대신 시뮬레이터로 동작을 재현합니다.

구현에는 **Claude Opus 등 AI 코딩 도구(GitHub Copilot 에이전트)** 를 적극적으로 활용했습니다.

| 구분 | 본인 수행 | AI 활용 |
|---|---|---|
| 요구사항·범위 | 기술 스택 분석, 기능 범위·우선순위 결정, [요구사항정의서](문서/요구사항정의서.md) 검토 | 초안 정리 |
| 설계 | 모듈 분리, 데이터 흐름(MQ·Outbox·DLQ), DB 3종 역할 분담, 전문·인터페이스 규격 결정 및 검토 | 설계 문서·ERD·인터페이스 정의서 초안 작성 |
| 구현 | 작업 지시, 생성 코드 리뷰, 수정 방향 결정 | 코드·테스트·스크립트·문서 생성 및 수정 |
| 검증 | 로컬 전체 스택 실행, 대시보드·Unity 동작 확인, 테스트 결과·CI 확인, 보안 점검 항목 반영 결정 | 테스트 작성, 빌드 실패 원인 분석 |

- AI가 생성한 코드도 모두 빌드·테스트(JUnit, Testcontainers 통합 테스트, xUnit)와 실행으로 확인한 뒤 반영했습니다.
- 다루지 않은 범위: 실제 RFID/PLC 하드웨어 연동, 이중화·고가용성, 운영 배포(Kubernetes 등), 부하 테스트, WebGL 빌드 실행.

## 8. 설계 문서
| 문서 | 내용 |
|---|---|
| [설계문서](문서/설계문서.md) | 아키텍처, 모듈 설계, 메시지 흐름, 보안 |
| [요구사항정의서](문서/요구사항정의서.md) | 기능·비기능 요구사항 |
| [인터페이스정의서](문서/인터페이스정의서.md) | TCP 전문, MQ 메시지, REST/STOMP, EAI XML |
| [ERD](문서/ERD.md) | tag_db / mes_db / ops_db 스키마 |
| [운영매뉴얼](문서/운영매뉴얼.md) | 기동·점검·장애 대응 |
| [unity-twin/README](unity-twin/README.md) | Unity 디지털 트윈 실행·구조·한계 |
| [frontend/README](frontend/README.md) | React 운영 콘솔 실행·아키텍처·화면·설계 대비 범위 |

## 9. 테스트 및 실행 방법

### 사전 설치
- JDK 21 (Eclipse Temurin), Git, Docker Desktop(WSL2), DBeaver Community
- 주요 버전: Spring Boot 4.1.3, Gradle 8.14.3 (Wrapper 포함)

### 테스트
```powershell
cd backend
.\gradlew.bat build                 # 단위 테스트
.\gradlew.bat build -Pintegration   # + Testcontainers 통합 테스트 (Docker 필요, CI와 동일)
dotnet test "..\unity-twin\Tests~\TwinCore.Tests"   # Unity Core xUnit 테스트
cd ..\frontend; npm ci; npm run typecheck; npm run lint; npm test   # 운영 콘솔 단위 테스트
npm run build; npm run test:e2e                                     # 운영 콘솔 E2E(데모 모드, Playwright)
```
GitHub Actions([`ci.yml`](.github/workflows/ci.yml))가 `main`/`develop` push와 PR마다 `./gradlew build -Pintegration`과 운영 콘솔 검증(타입·린트·Jest·빌드·Playwright)을 실행하고 테스트 리포트를 아티팩트로 올립니다.

### 실행 순서 (PowerShell, 저장소 루트)
```powershell
# 1. infra\.env 생성 (모든 비밀번호·토큰을 강한 무작위 값으로 채움, 최초 1회)
powershell -ExecutionPolicy Bypass -File scripts\init-env.ps1

# 2. 환경변수 로드
. .\scripts\load-env.ps1

# 3. 인프라 기동 (PostgreSQL, MySQL, MariaDB, RabbitMQ, Prometheus, Alertmanager, Grafana)
docker compose -f infra\docker-compose.yml --env-file infra\.env up -d

# 4. 빌드
cd backend; .\gradlew.bat build; cd ..

# 5. 전체 서비스 + 시뮬레이터 기동 / 중지
.\scripts\start-all.ps1 -WithSimulator
.\scripts\stop-all.ps1
```

기동 후 확인
- 웹 대시보드: http://localhost:8080/ → `admin`으로 **로그인하면** 실시간(WebSocket) 수신이 시작됩니다(공장 맵·수리 구역, 설비, 알람, 검사 판정 / 공정 실적, KPI).
- React 운영 콘솔: `cd frontend; npm install; npm run dev` → http://localhost:3100 (core-api 계정으로 로그인). 백엔드 없이 보려면 `$env:SF_MODE='demo'; npm run dev` 후 `admin`/`demo`.
- Swagger: http://localhost:8080/swagger-ui.html (`POST /api/auth/token`으로 토큰 발급 후 Authorize)
- Grafana: http://localhost:3000 (`GRAFANA_USER`/`GRAFANA_PASSWORD`) → SmartFactory / SmartFactory Overview
- 점검 수동 실행: `Invoke-RestMethod -Method Post 'http://localhost:8082/api/inspections/run?type=DAILY'` (주간: `type=WEEKLY`)
- Alertmanager: http://localhost:9093 (발생 알람은 core-api 알람 목록에 `PROMETHEUS`로 등록)
- 시뮬레이터 검사 시나리오: `app.simulator.ng-probability`(기본 0.3), `terminal-id`(PDA-01), `judge-delay-ticks`, `repair-ticks` (차량은 8m 간격을 유지하고, NG 차량은 검사 스테이션에서 수리 리프트로 곧게 내려가 1대씩 수리받은 뒤 복귀 차선(x=308)으로 올라와 검사 앞 라인에 합류. 합류 차량은 정지선(x=300)을 이미 지난 본선 차량이 합류 지점을 통과할 때까지 대기 지점에서 기다리고, 그동안 뒤따르는 본선 차량은 정지선에서 멈춰 교착 없이 번갈아 진행)
- ERP 장애 모의: `Invoke-RestMethod -Method Put 'http://localhost:8081/mock/erp/fail-rate?value=1.0'`
- ERP 작업지시 수신(인바운드) 모의: `Invoke-RestMethod -Method Post 'http://localhost:8081/mock/erp/push-work-order?count=3'` → eai-hub 가 XML 검증 후 MQ → core-api 가 MES 작업지시 등록 (인증 키: `infra\.env`의 `EAI_INBOUND_KEY`)

계정: `admin`(ADMIN, OPERATOR) / `operator`(OPERATOR). 비밀번호와 JWT 서명키는 `infra\.env`의 `APP_ADMIN_PASSWORD`, `APP_OPERATOR_PASSWORD`, `JWT_SECRET`.

### 포트
Docker 인프라 포트는 기본적으로 `127.0.0.1`에만 바인딩됩니다(`SF_BIND_ADDR`로 변경 가능).

| 대상 | 포트 |
|---|---|
| core-api | 8080 (Swagger: /swagger-ui.html, WebSocket: /ws) |
| React 운영 콘솔 (frontend) | 3100 |
| eai-hub | 8081 |
| batch-monitor | 8082 |
| plc-connector | 8083 |
| tag-gateway | 8084 (TCP 9000) |
| simulator Modbus Slave | 5020 |
| PostgreSQL / MySQL / MariaDB | 5432 / 3306 / 3307 |
| RabbitMQ / 관리 콘솔 | 5672 / 15672 |
| Prometheus / Alertmanager / Grafana | 9090 / 9093 / 3000 |

### 보안 설정
- **기본 비밀번호 없음**: DB·MQ·Grafana 비밀번호, `JWT_SECRET`, `APP_ADMIN_PASSWORD`/`APP_OPERATOR_PASSWORD`, `ALERT_WEBHOOK_TOKEN`, `EAI_INBOUND_KEY`에 하드코딩 기본값이 없습니다. 값이 없으면 docker compose와 각 서비스가 기동 시 실패합니다(fail-fast). 특히 JWT 서명키(32자↑), 관리자·운영자 비밀번호(12자↑), webhook 토큰·EAI 인바운드 키(16자↑)는 길이가 짧거나 `change_me`·과거 공개 기본값이면 서비스가 기동을 거부합니다.
- **과거 기본값 주의**: 이전 커밋에는 개발용 기본값(`admin1234!`, `operator1234!`, `change_me`, `local-dev-*` 토큰 등)이 남아 있습니다. 과거 버전으로 배포한 환경이 있다면 **모든 비밀번호·토큰을 즉시 교체**해야 합니다.
- **WebSocket**: STOMP CONNECT 시 `Authorization: Bearer <JWT>`가 필요하고(`WS_REQUIRE_AUTH`), 허용 Origin은 `WS_ALLOWED_ORIGINS`(기본 `http://localhost:8080,http://127.0.0.1:8080,http://localhost:3100,http://127.0.0.1:3100`)로 제한합니다. 클라이언트는 `/topic/**` 구독만 가능하고 SEND는 거부됩니다.
- **포트 노출**: DB, RabbitMQ 관리 콘솔, Prometheus, Grafana 등은 로컬(`127.0.0.1`)에서만 접근됩니다. 외부 공개가 필요하면 `SF_BIND_ADDR`를 지정하고 방화벽·리버스 프록시로 제한하세요.
- 기존에 과거 기본 비밀번호로 만든 로컬 Docker 볼륨이 있다면, 새 `.env`와 비밀번호가 달라 DB 접속이 실패합니다. 이때는 `docker compose -f infra\docker-compose.yml --env-file infra\.env down -v`로 볼륨을 초기화하세요(데이터 삭제).
