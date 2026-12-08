package com.smartfactory.batch;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.YearMonth;
import java.time.format.DateTimeFormatter;
import java.time.temporal.ChronoUnit;
import java.util.List;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/** 일일 점검 항목. 각 항목 결과를 inspection_result 에 저장하고, 이상이면 alarm 을 등록한다. */
@Service
public class InspectionService {

    public static final String OK = "OK";
    public static final String WARN = "WARN";
    public static final String FAIL = "FAIL";

    public record Result(String item, String result, String detail) {
    }

    private final JdbcClient ops;
    private final JdbcClient tag;
    private final InspectionProperties props;

    public InspectionService(@Qualifier("opsJdbcClient") JdbcClient ops, @Qualifier("tagJdbcClient") JdbcClient tag,
                             InspectionProperties props) {
        this.ops = ops;
        this.tag = tag;
        this.props = props;
    }

    /** 차량에 매핑된 ACTIVE 태그 중 일정 시간 이상 미수신 태그 */
    public Result silentTags(Instant now) {
        Timestamp threshold = Timestamp.from(now.minus(props.tagSilenceMinutes(), ChronoUnit.MINUTES));
        List<String> tags = tag.sql("""
                        SELECT t.tag_id FROM tag t
                        JOIN tag_vehicle_map m ON m.tag_id = t.tag_id AND m.unmapped_at IS NULL
                        WHERE t.status = 'ACTIVE' AND (t.last_seen_at IS NULL OR t.last_seen_at < ?)
                        ORDER BY t.tag_id""")
                .param(threshold).query(String.class).list();
        return toResult("SILENT_TAG", tags, "미수신 " + props.tagSilenceMinutes() + "분 이상");
    }

    public Result lowBatteryTags() {
        List<String> tags = tag.sql("""
                        SELECT tag_id || '(' || battery || '%)' FROM tag
                        WHERE status = 'ACTIVE' AND battery IS NOT NULL AND battery < ? ORDER BY battery""")
                .param(props.lowBattery()).query(String.class).list();
        return toResult("LOW_BATTERY", tags, "배터리 " + props.lowBattery() + "% 미만");
    }

    /** 최근 구간 IF 실패 중 아직 재전송되지 않은 건 */
    public Result interfaceFailures(Instant now) {
        List<String> ids = ops.sql("""
                        SELECT CONCAT(target_system, '#', if_id) FROM if_message_log
                        WHERE status = 'FAIL' AND created_at >= ? ORDER BY if_id""")
                .param(Timestamp.from(now.minus(props.ifFailWindow()))).query(String.class).list();
        return toResult("IF_FAIL", ids, "IF 실패(미재전송)");
    }

    /** location_history 다음 달 파티션 사전 생성 (이미 있으면 OK) */
    public Result ensureNextPartition(LocalDate today) {
        YearMonth next = YearMonth.from(today).plusMonths(1);
        String name = "location_history_" + next.format(DateTimeFormatter.ofPattern("yyyyMM"));
        try {
            tag.sql("CREATE TABLE IF NOT EXISTS " + name + " PARTITION OF location_history FOR VALUES FROM ('"
                    + next.atDay(1) + "') TO ('" + next.plusMonths(1).atDay(1) + "')").update();
            return new Result("PARTITION", OK, name);
        } catch (RuntimeException e) {
            return new Result("PARTITION", FAIL, name + " 생성 실패: " + e.getMessage());
        }
    }

    public void save(LocalDate checkDate, Result r) {
        String detail = r.detail() == null ? null : r.detail().substring(0, Math.min(2000, r.detail().length()));
        ops.sql("INSERT INTO inspection_result (check_date, check_item, result, detail) VALUES (?, ?, ?, ?)")
                .params(checkDate, r.item(), r.result(), detail).update();
        if (!OK.equals(r.result())) {
            String message = "[일일점검] " + r.item() + " " + r.result() + ": " + detail;
            ops.sql("INSERT INTO alarm (level, source, message) VALUES (?, 'batch-monitor', ?)")
                    .params(FAIL.equals(r.result()) ? "CRITICAL" : "WARN", message.substring(0, Math.min(1000, message.length())))
                    .update();
        }
    }

    private static Result toResult(String item, List<String> hits, String label) {
        if (hits.isEmpty()) {
            return new Result(item, OK, label + " 0건");
        }
        List<String> sample = hits.subList(0, Math.min(20, hits.size()));
        return new Result(item, WARN, label + " " + hits.size() + "건: " + String.join(", ", sample)
                + (hits.size() > sample.size() ? " ..." : ""));
    }
}
