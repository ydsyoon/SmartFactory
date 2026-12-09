-- 검사 NG → 수리 → 재검사 루프: 수리 공정과 결함 테이블

INSERT INTO process_master (process_code, name, seq, line_id) VALUES ('REPAIR', '수리', 35, 'L1');

CREATE TABLE defect (
    defect_id    BIGINT      NOT NULL AUTO_INCREMENT PRIMARY KEY,
    wo_no        VARCHAR(20) NOT NULL,
    vin          VARCHAR(17) NOT NULL,
    process_code VARCHAR(20) NOT NULL COMMENT '검출 공정',
    defect_code  VARCHAR(6)  NOT NULL,
    terminal_id  VARCHAR(10) COMMENT '판정 단말 (REST 판정 시 사용자)',
    status       VARCHAR(10) NOT NULL DEFAULT 'OPEN' COMMENT 'OPEN/REPAIRED',
    detected_at  DATETIME(3) NOT NULL,
    repaired_at  DATETIME(3),
    CONSTRAINT fk_defect_wo FOREIGN KEY (wo_no) REFERENCES work_order (wo_no),
    KEY ix_defect_vin_status (vin, status),
    KEY ix_defect_detected_at (detected_at)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;
