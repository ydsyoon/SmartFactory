-- MariaDB ops_db : 인터페이스/운영 DB

CREATE TABLE if_message_log (
    if_id         BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
    direction     VARCHAR(3)   NOT NULL COMMENT 'IN/OUT',
    target_system VARCHAR(20)  NOT NULL,
    payload       LONGTEXT     NOT NULL,
    status        VARCHAR(10)  NOT NULL COMMENT 'SUCCESS/FAIL/RETRY',
    retry_cnt     INT          NOT NULL DEFAULT 0,
    error_message VARCHAR(1000),
    created_at    DATETIME(3)  NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    KEY ix_if_message_log_status (status, created_at)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE outbox_event (
    event_id       CHAR(36)    NOT NULL PRIMARY KEY,
    aggregate_type VARCHAR(50) NOT NULL,
    payload        LONGTEXT    NOT NULL,
    published      TINYINT(1)  NOT NULL DEFAULT 0,
    created_at     DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    KEY ix_outbox_event_published (published, created_at)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE inspection_result (
    id         BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
    check_date DATE         NOT NULL,
    check_item VARCHAR(50)  NOT NULL,
    result     VARCHAR(10)  NOT NULL COMMENT 'OK/WARN/FAIL',
    detail     VARCHAR(2000),
    created_at DATETIME(3)  NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    KEY ix_inspection_result_date (check_date)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE alarm (
    alarm_id   BIGINT        NOT NULL AUTO_INCREMENT PRIMARY KEY,
    level      VARCHAR(10)   NOT NULL COMMENT 'INFO/WARN/CRITICAL',
    source     VARCHAR(50)   NOT NULL,
    message    VARCHAR(1000) NOT NULL,
    ack_yn     CHAR(1)       NOT NULL DEFAULT 'N',
    created_at DATETIME(3)   NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    KEY ix_alarm_ack (ack_yn, created_at)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE audit_log (
    id         BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
    user_id    VARCHAR(50)  NOT NULL,
    action     VARCHAR(50)  NOT NULL,
    target     VARCHAR(200),
    ip         VARCHAR(45),
    created_at DATETIME(3)  NOT NULL DEFAULT CURRENT_TIMESTAMP(3)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;
