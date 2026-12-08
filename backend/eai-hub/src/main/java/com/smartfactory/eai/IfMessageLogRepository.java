package com.smartfactory.eai;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;

/** ops_db.if_message_log 송수신 이력 */
@Repository
public class IfMessageLogRepository {

    public static final String SUCCESS = "SUCCESS";
    public static final String FAIL = "FAIL";

    private final JdbcClient jdbc;

    public IfMessageLogRepository(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    public boolean alreadySucceeded(String messageKey, String targetSystem) {
        return jdbc.sql("""
                        SELECT COUNT(*) FROM if_message_log
                        WHERE message_key = ? AND target_system = ? AND status = 'SUCCESS'""")
                .params(messageKey, targetSystem).query(Integer.class).single() > 0;
    }

    public void log(String targetSystem, String messageKey, String payload, String status, int retryCnt, String error) {
        jdbc.sql("""
                        INSERT INTO if_message_log (direction, target_system, message_key, payload, status, retry_cnt, error_message)
                        VALUES ('OUT', ?, ?, ?, ?, ?, ?)""")
                .params(targetSystem, messageKey, payload, status, retryCnt,
                        error == null ? null : error.substring(0, Math.min(error.length(), 1000)))
                .update();
    }
}
