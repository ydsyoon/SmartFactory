-- PostgreSQL tag_db : 스마트태그 운영 DB

CREATE TABLE zone (
    zone_id      VARCHAR(20) PRIMARY KEY,
    process_code VARCHAR(20) NOT NULL,
    name         VARCHAR(100),
    polygon      JSONB
);

CREATE TABLE reader (
    reader_id VARCHAR(10) PRIMARY KEY,
    ip        VARCHAR(45) NOT NULL,
    port      INT         NOT NULL,
    zone_id   VARCHAR(20) REFERENCES zone (zone_id),
    status    VARCHAR(10) NOT NULL DEFAULT 'OFFLINE'
);

CREATE TABLE tag (
    tag_id       VARCHAR(16) PRIMARY KEY,
    tag_type     VARCHAR(10) NOT NULL,
    battery      SMALLINT,
    status       VARCHAR(10) NOT NULL DEFAULT 'ACTIVE',
    last_seen_at TIMESTAMPTZ
);

CREATE TABLE vehicle (
    vin             VARCHAR(17) PRIMARY KEY,
    model           VARCHAR(30) NOT NULL,
    color           VARCHAR(20),
    spec_code       VARCHAR(30),
    current_zone_id VARCHAR(20) REFERENCES zone (zone_id)
);

CREATE TABLE tag_vehicle_map (
    id          BIGSERIAL PRIMARY KEY,
    tag_id      VARCHAR(16) NOT NULL REFERENCES tag (tag_id),
    vin         VARCHAR(17) NOT NULL REFERENCES vehicle (vin),
    mapped_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    unmapped_at TIMESTAMPTZ
);

-- 태그 1개는 동시에 1대의 차량에만 매핑
CREATE UNIQUE INDEX ux_tag_vehicle_map_active ON tag_vehicle_map (tag_id) WHERE unmapped_at IS NULL;

-- 위치 이력: 월 단위 파티션 (batch-monitor 가 다음 달 파티션 사전 생성)
CREATE TABLE location_history (
    id      BIGINT GENERATED ALWAYS AS IDENTITY,
    tag_id  VARCHAR(16)   NOT NULL,
    vin     VARCHAR(17),
    x       NUMERIC(10, 3) NOT NULL,
    y       NUMERIC(10, 3) NOT NULL,
    zone_id VARCHAR(20),
    rssi    SMALLINT,
    read_at TIMESTAMPTZ   NOT NULL,
    PRIMARY KEY (id, read_at)
) PARTITION BY RANGE (read_at);

CREATE TABLE location_history_default PARTITION OF location_history DEFAULT;

CREATE INDEX ix_location_history_vin_time ON location_history (vin, read_at);
CREATE INDEX ix_location_history_tag_time ON location_history (tag_id, read_at);

INSERT INTO zone (zone_id, process_code, name) VALUES
    ('Z-BODY', 'BODY', '차체'),
    ('Z-PAINT', 'PAINT', '도장'),
    ('Z-TRIM', 'TRIM', '의장'),
    ('Z-INSP', 'INSP', '검사');
