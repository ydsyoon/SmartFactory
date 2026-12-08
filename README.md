# SmartFactory - 스마트태그 기반 차량 위치추적·생산추적 시스템

설계: [문서/설계문서.md](문서/설계문서.md)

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

# 4. 애플리케이션 실행
.\gradlew.bat :core-api:bootRun
```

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
