# ERD

DB가 3개로 분리되어 있어 DB 간에는 FK가 없습니다(VIN, woNo 등 업무 키로 논리 연결). 스키마 원본은 `backend/core-api/src/main/resources/db/migration/{tag,mes,ops}` Flyway 스크립트입니다.

## PostgreSQL – tag_db (스마트태그 운영)

```mermaid
erDiagram
    zone ||--o{ reader : "설치"
    zone ||--o{ vehicle : "current_zone_id"
    tag ||--o{ tag_vehicle_map : ""
    vehicle ||--o{ tag_vehicle_map : ""
    zone {
        varchar zone_id PK
        varchar process_code
        varchar name
        jsonb polygon "좌표 다각형, Z-REPAIR(300~400, 50~80) 포함"
    }
    reader {
        varchar reader_id PK
        varchar ip
        int port
        varchar zone_id FK "RD-05 = Z-REPAIR"
        varchar status
    }
    tag {
        varchar tag_id PK
        varchar tag_type "RFID/UWB"
        smallint battery
        varchar status "ACTIVE/INACTIVE/LOST"
        timestamptz last_seen_at
    }
    vehicle {
        varchar vin PK
        varchar model
        varchar color
        varchar spec_code
        varchar current_zone_id FK
    }
    tag_vehicle_map {
        bigserial id PK
        varchar tag_id FK "활성 매핑 1건(부분 유니크)"
        varchar vin FK
        timestamptz mapped_at
        timestamptz unmapped_at
    }
    location_history {
        bigint id PK
        timestamptz read_at PK "월 단위 RANGE 파티션"
        varchar tag_id
        varchar vin
        numeric x
        numeric y
        varchar zone_id
        smallint rssi
    }
```

## MySQL – mes_db (MES-Lite)

```mermaid
erDiagram
    process_master ||--o{ process_result : ""
    work_order ||--o{ process_result : ""
    process_master ||--o{ equipment : ""
    work_order ||--o{ defect : ""
    equipment ||--o{ equipment_status_log : ""
    work_order {
        varchar wo_no PK
        varchar vin UK
        varchar model
        date plan_date
        varchar status "PLANNED/IN_PROGRESS/COMPLETED/SHIPPED/CANCELED"
    }
    process_master {
        varchar process_code PK
        varchar name
        int seq "BODY 10, PAINT 20, TRIM 30, REPAIR 35, INSP 40"
        varchar line_id
    }
    process_result {
        bigint id PK
        varchar wo_no FK
        varchar vin
        varchar process_code FK
        datetime in_time
        datetime out_time
        varchar result "OK/NG"
    }
    defect {
        bigint defect_id PK
        varchar wo_no FK
        varchar vin "ix (vin, status)"
        varchar process_code "검출 공정(INSP)"
        varchar defect_code
        varchar terminal_id "판정 단말 또는 사용자"
        varchar status "OPEN/REPAIRED"
        datetime detected_at
        datetime repaired_at
    }
    equipment {
        varchar equip_id PK
        varchar process_code FK
        varchar plc_ip
        json register_map
        varchar status "STOP/RUN/ALARM"
    }
    equipment_status_log {
        bigint id PK
        varchar equip_id
        tinyint state
        bigint counter
        datetime collected_at
    }
    inventory {
        varchar location_code PK
        varchar vin PK
        int qty
        datetime updated_at
    }
```

## MariaDB – ops_db (인터페이스/운영)

```mermaid
erDiagram
    if_message_log {
        bigint if_id PK
        varchar direction "IN/OUT"
        varchar target_system "ERP/MES_FILE"
        varchar message_key "eventId"
        longtext payload
        varchar status "SUCCESS/FAIL/RESENT"
        int retry_cnt
        varchar error_message
        datetime created_at
    }
    outbox_event {
        char event_id PK
        varchar aggregate_type
        longtext payload
        tinyint published
        datetime created_at
    }
    inspection_result {
        bigint id PK
        date check_date
        varchar period "DAILY/WEEKLY"
        varchar check_item "일일: SILENT_TAG/LOW_BATTERY/IF_FAIL/PARTITION, 주간: READ_TREND/BATTERY_PLAN/IF_FAIL_RATE/UNACKED_ALARM/STORAGE"
        varchar result "OK/WARN/FAIL"
        varchar detail
    }
    alarm {
        bigint alarm_id PK
        varchar level "INFO/WARN/CRITICAL"
        varchar source "equipId/batch-monitor/단말ID/PROMETHEUS"
        varchar message
        char ack_yn
        datetime created_at
    }
    audit_log {
        bigint id PK
        varchar user_id
        varchar action
        varchar target
        varchar ip
        datetime created_at
    }
```

batch-monitor는 같은 ops_db에 Spring Batch 메타 테이블(`BATCH_*`, 기동 시 자동 생성)을 사용합니다. Quartz는 메모리 JobStore라 테이블이 없습니다.
