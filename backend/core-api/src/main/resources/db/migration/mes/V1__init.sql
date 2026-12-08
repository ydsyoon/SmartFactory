-- MySQL mes_db : MES DB

CREATE TABLE process_master (
    process_code VARCHAR(20)  NOT NULL PRIMARY KEY,
    name         VARCHAR(100) NOT NULL,
    seq          INT          NOT NULL,
    line_id      VARCHAR(20)  NOT NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE work_order (
    wo_no     VARCHAR(20) NOT NULL PRIMARY KEY,
    vin       VARCHAR(17) NOT NULL,
    model     VARCHAR(30) NOT NULL,
    plan_date DATE        NOT NULL,
    status    VARCHAR(15) NOT NULL DEFAULT 'PLANNED',
    UNIQUE KEY ux_work_order_vin (vin),
    KEY ix_work_order_plan_date (plan_date)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE process_result (
    id           BIGINT      NOT NULL AUTO_INCREMENT PRIMARY KEY,
    wo_no        VARCHAR(20) NOT NULL,
    vin          VARCHAR(17) NOT NULL,
    process_code VARCHAR(20) NOT NULL,
    in_time      DATETIME(3) NOT NULL,
    out_time     DATETIME(3),
    result       VARCHAR(2),
    CONSTRAINT fk_process_result_wo FOREIGN KEY (wo_no) REFERENCES work_order (wo_no),
    CONSTRAINT fk_process_result_proc FOREIGN KEY (process_code) REFERENCES process_master (process_code),
    KEY ix_process_result_vin (vin),
    KEY ix_process_result_in_time (in_time)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE equipment (
    equip_id     VARCHAR(20)  NOT NULL PRIMARY KEY,
    process_code VARCHAR(20)  NOT NULL,
    plc_ip       VARCHAR(45)  NOT NULL,
    register_map JSON,
    status       VARCHAR(10)  NOT NULL DEFAULT 'STOP',
    CONSTRAINT fk_equipment_proc FOREIGN KEY (process_code) REFERENCES process_master (process_code)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE equipment_status_log (
    id           BIGINT      NOT NULL AUTO_INCREMENT PRIMARY KEY,
    equip_id     VARCHAR(20) NOT NULL,
    state        TINYINT     NOT NULL,
    counter      BIGINT      NOT NULL,
    collected_at DATETIME(3) NOT NULL,
    KEY ix_equipment_status_log (equip_id, collected_at)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE inventory (
    location_code VARCHAR(20) NOT NULL,
    vin           VARCHAR(17) NOT NULL,
    qty           INT         NOT NULL DEFAULT 1,
    updated_at    DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
    PRIMARY KEY (location_code, vin)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO process_master (process_code, name, seq, line_id) VALUES
    ('BODY', '차체', 10, 'L1'),
    ('PAINT', '도장', 20, 'L1'),
    ('TRIM', '의장', 30, 'L1'),
    ('INSP', '검사', 40, 'L1');
