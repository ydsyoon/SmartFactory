package com.smartfactory.batch;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.YearMonth;
import java.time.format.DateTimeFormatter;
import java.time.temporal.ChronoUnit;
import java.util.List;
import java.util.Locale;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/** 일일/주간 점검 항목. 각 항목 결과를 inspection_result 에 저장하고, 이상이면 alarm 을 등록한다. */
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

    // ---------------------------------------------------------------- 주간 점검

    /** 최근 7일 태그 인식량을 직전 7일과 비교. 급감은 리더 장애/설치 위치 이상의 신호다. */
    public Result readTrend(Instant now) {
        Timestamp end = Timestamp.from(now);
        Timestamp mid = Timestamp.from(now.minus(7, ChronoUnit.DAYS));
        Timestamp start = Timestamp.from(now.minus(14, ChronoUnit.DAYS));
        long current = tag.sql("SELECT COUNT(*) FROM location_history WHERE read_at >= ? AND read_at < ?")
                .params(mid, end).query(Long.class).single();
        long previous = tag.sql("SELECT COUNT(*) FROM location_history WHERE read_at >= ? AND read_at < ?")
                .params(start, mid).query(Long.class).single();
        String detail = "최근 7일 " + current + "건 / 직전 7일 " + previous + "건";
        if (previous == 0) {
            return new Result("READ_TREND", OK, detail + " (비교 기준 없음)");
        }
        double change = (double) (current - previous) / previous;
        detail += String.format(Locale.ROOT, " (%+.1f%%)", change * 100);
        return new Result("READ_TREND", -change > props.weekly().readDropRate() ? WARN : OK, detail);
    }

    /** 교체 계획 대상(경고 기준보다 높은 계획 기준) 배터리 목록. 다음 주 교체 작업 지시용. */
    public Result batteryReplacementPlan() {
        List<String> tags = tag.sql("""
                        SELECT tag_id || '(' || battery || '%)' FROM tag
                        WHERE status = 'ACTIVE' AND battery IS NOT NULL AND battery < ? ORDER BY battery""")
                .param(props.weekly().batteryPlan()).query(String.class).list();
        return toResult("BATTERY_PLAN", tags, "교체 계획(배터리 " + props.weekly().batteryPlan() + "% 미만)");
    }

    /** 최근 7일 대상 시스템별 IF 실패율 */
    public Result interfaceFailRate(Instant now) {
        record Stat(String target, long total, long fail) {
        }
        List<Stat> stats = ops.sql("""
                        SELECT target_system, COUNT(*) AS total, SUM(CASE WHEN status = 'FAIL' THEN 1 ELSE 0 END) AS fail
                        FROM if_message_log WHERE created_at >= ? GROUP BY target_system ORDER BY target_system""")
                .param(Timestamp.from(now.minus(7, ChronoUnit.DAYS)))
                .query((rs, n) -> new Stat(rs.getString("target_system"), rs.getLong("total"), rs.getLong("fail")))
                .list();
        if (stats.isEmpty()) {
            return new Result("IF_FAIL_RATE", OK, "최근 7일 IF 이력 없음");
        }
        boolean warn = false;
        StringBuilder detail = new StringBuilder();
        for (Stat s : stats) {
            double rate = (double) s.fail() / s.total();
            warn |= rate > props.weekly().ifFailRate();
            if (!detail.isEmpty()) {
                detail.append(", ");
            }
            detail.append(String.format(Locale.ROOT, "%s %d/%d (%.1f%%)", s.target(), s.fail(), s.total(), rate * 100));
        }
        return new Result("IF_FAIL_RATE", warn ? WARN : OK, detail.toString());
    }

    /** 장기 미확인 알람: 운영자 확인(ACK) 프로세스가 지켜지는지 점검 */
    public Result staleUnackedAlarms(Instant now) {
        List<String> ids = ops.sql("""
                        SELECT CONCAT('#', alarm_id, ' ', source) FROM alarm
                        WHERE ack_yn = 'N' AND created_at < ? ORDER BY alarm_id""")
                .param(Timestamp.from(now.minus(props.weekly().unackedAlarmDays(), ChronoUnit.DAYS)))
                .query(String.class).list();
        return toResult("UNACKED_ALARM", ids, props.weekly().unackedAlarmDays() + "일 이상 미확인 알람");
    }

    /** tag_db 용량과 위치 이력 파티션 수 (보관 정책/아카이빙 판단용) */
    public Result storageUsage() {
        long bytes = tag.sql("SELECT pg_database_size(current_database())").query(Long.class).single();
        int partitions = tag.sql("""
                        SELECT COUNT(*) FROM pg_inherits i JOIN pg_class p ON p.oid = i.inhparent
                        WHERE p.relname = 'location_history'""")
                .query(Integer.class).single();
        double gb = bytes / 1024.0 / 1024 / 1024;
        String detail = String.format(Locale.ROOT, "tag_db %.2fGB (기준 %.0fGB), location_history 파티션 %d개",
                gb, props.weekly().storageWarnGb(), partitions);
        return new Result("STORAGE", gb > props.weekly().storageWarnGb() ? WARN : OK, detail);
    }

    public void save(LocalDate checkDate, InspectionPeriod period, Result r) {
        String detail = r.detail() == null ? null : r.detail().substring(0, Math.min(2000, r.detail().length()));
        ops.sql("INSERT INTO inspection_result (check_date, period, check_item, result, detail) VALUES (?, ?, ?, ?, ?)")
                .params(checkDate, period.name(), r.item(), r.result(), detail).update();
        if (!OK.equals(r.result())) {
            String message = "[" + period.label() + "] " + r.item() + " " + r.result() + ": " + detail;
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
