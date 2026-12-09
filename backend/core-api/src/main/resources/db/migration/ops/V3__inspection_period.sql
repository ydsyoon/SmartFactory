-- 주간 점검 결과를 일일 점검과 구분
ALTER TABLE inspection_result
    ADD COLUMN period VARCHAR(10) NOT NULL DEFAULT 'DAILY' COMMENT 'DAILY/WEEKLY' AFTER check_date,
    ADD KEY ix_inspection_result_period (period, check_date);
