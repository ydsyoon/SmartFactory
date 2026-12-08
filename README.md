# SmartFactory - 스마트태그 기반 차량 위치추적·생산추적 시스템

현대오토에버 스마트팩토리(스마트태그) 채용공고의 기술 스택(Java Spring, RDBMS 3종, RFID/Socket/PLC/EAI, MES, 모니터링, Unity)을 모두 사용하는 포트폴리오 프로젝트입니다.

- 설계: [문서/설계문서.md](문서/설계문서.md)
- 산출물: [요구사항정의서](문서/요구사항정의서.md), [인터페이스정의서](문서/인터페이스정의서.md), [ERD](문서/ERD.md), [운영매뉴얼](문서/운영매뉴얼.md)

## 모듈
| 모듈 | 역할 |
|---|---|
| `backend/common` | 이벤트 DTO, MQ 이름, 리더 전문 코덱 |
| `backend/tag-gateway` | Netty TCP 서버: 리더 전문 수신, 중복 제거, MQ 발행 |
| `backend/plc-connector` | PLC4X Modbus TCP 폴링 → 설비 상태 이벤트 |
| `backend/core-api` | 태그·위치·공정 처리, REST(JWT), WebSocket, 웹 대시보드, Flyway(DB 3종) |
| `backend/mes-lite` | 작업지시, 공정실적, 설비, 재고 (JPA/MySQL) |
| `backend/eai-hub` | Spring Integration: XML 파일 아카이브, ERP 송신(재시도/DLQ), Mock ERP |
| `backend/batch-monitor` | Spring Batch + Quartz 일일 점검, 파티션 생성 |
| `backend/simulator` | 리더(Netty 클라이언트), PLC(Modbus 슬레이브), 차량 이동 시뮬레이션 |
| `unity-twin` | Unity 3D 디지털트윈 C# 스크립트 뼈대(미검증) |

## 사전 설치
- JDK 21 (Eclipse Temurin), Git, Docker Desktop(WSL2), DBeaver Community
- 주요 버전: Spring Boot 4.1.3, Gradle 8.14.3 (Wrapper 포함)

## 실행 순서 (PowerShell)
```powershell
# 1. 환경변수 로드 (infra\.env 없으면 .env.example 복사 후 값 수정)
. .\scripts\load-env.ps1

# 2. 인프라 기동 (PostgreSQL, MySQL, MariaDB, RabbitMQ, Prometheus, Grafana)
docker compose -f infra\docker-compose.yml --env-file infra\.env up -d

# 3. 빌드 / 테스트
cd backend
.\gradlew.bat build                 # 단위 테스트
.\gradlew.bat test -Pintegration    # Testcontainers 통합 테스트 (Docker 필요)

# 4. 전체 서비스 + 시뮬레이터 기동 / 중지 (저장소 루트에서)
cd ..
.\scripts\start-all.ps1 -WithSimulator
.\scripts\stop-all.ps1
```

기동 후 확인
- 웹 대시보드: http://localhost:8080/ (공장 맵, 설비, 알람 실시간 / 로그인 후 공정 실적)
- Swagger: http://localhost:8080/swagger-ui.html (`POST /api/auth/token`으로 토큰 발급 후 Authorize)
- Grafana: http://localhost:3000 → SmartFactory / SmartFactory Overview
- 일일 점검 수동 실행: `Invoke-RestMethod -Method Post http://localhost:8082/api/inspections/run`
- ERP 장애 모의: `Invoke-RestMethod -Method Put 'http://localhost:8081/mock/erp/fail-rate?value=1.0'`

계정: `admin`(ADMIN, OPERATOR) / `operator`(OPERATOR). 비밀번호와 JWT 서명키는 `infra\.env`의 `APP_ADMIN_PASSWORD`, `APP_OPERATOR_PASSWORD`, `JWT_SECRET`.

## 포트
| 대상 | 포트 |
|---|---|
| core-api | 8080 (Swagger: /swagger-ui.html) |
| eai-hub | 8081 |
| batch-monitor | 8082 |
| plc-connector | 8083 |
| tag-gateway | 8084 (TCP 9000) |
| simulator Modbus Slave | 5020 |
| PostgreSQL / MySQL / MariaDB | 5432 / 3306 / 3307 |
| RabbitMQ / 관리 콘솔 | 5672 / 15672 |
| Prometheus / Grafana | 9090 / 3000 |
