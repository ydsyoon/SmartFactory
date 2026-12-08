-- EAI 중복 송신 방지용 메시지 키(이벤트 ID)
ALTER TABLE if_message_log
    ADD COLUMN message_key VARCHAR(64) NULL AFTER target_system,
    ADD KEY ix_if_message_log_key (message_key, target_system, status);
