package com.smartfactory.batch;

import static org.assertj.core.api.Assertions.assertThat;

import java.nio.file.Path;
import java.time.LocalDate;
import java.time.ZoneId;
import java.time.YearMonth;
import java.time.format.DateTimeFormatter;
import java.util.List;
import org.flywaydb.core.Flyway;
import org.junit.jupiter.api.Test;
import org.springframework.batch.core.BatchStatus;
import org.springframework.batch.core.job.JobExecution;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.testcontainers.containers.JdbcDatabaseContainer;
import org.testcontainers.junit.jupiter.Container;
import org.testcontainers.junit.jupiter.Testcontainers;
import org.testcontainers.mariadb.MariaDBContainer;
import org.testcontainers.postgresql.PostgreSQLContainer;

/** 일일/주간 점검 Job 을 실제 DB(PostgreSQL, MariaDB)에 대해 실행한다. 스키마는 core-api Flyway 스크립트를 그대로 사용. */
@org.junit.jupiter.api.Tag("integration")
@SpringBootTest(properties = "spring.flyway.enabled=false")
@Testcontainers(disabledWithoutDocker = true)
class DailyInspectionJobIntegrationTest {

    @Container
    static final PostgreSQLContainer POSTGRES = new PostgreSQLContainer("postgres:16");

    @Container
    static final MariaDBContainer MARIADB = new MariaDBContainer("mariadb:11");

    static final Path MIGRATIONS = Path.of("..", "core-api", "src", "main", "resources", "db", "migration").toAbsolutePath();

    @DynamicPropertySource
    static void props(DynamicPropertyRegistry registry) {
        migrate(POSTGRES, "tag");
        migrate(MARIADB, "ops");
        register(registry, "tag", POSTGRES);
        register(registry, "ops", MARIADB);
    }

    private static void migrate(JdbcDatabaseContainer<?> db, String name) {
        Flyway.configure().dataSource(db.getJdbcUrl(), db.getUsername(), db.getPassword())
                .locations("filesystem:" + MIGRATIONS.resolve(name)).load().migrate();
    }

    private static void register(DynamicPropertyRegistry registry, String name, JdbcDatabaseContainer<?> db) {
        registry.add("app.datasource." + name + ".url", db::getJdbcUrl);
        registry.add("app.datasource." + name + ".username", db::getUsername);
        registry.add("app.datasource." + name + ".password", db::getPassword);
    }

    @Autowired
    InspectionRunner runner;

    @Autowired
    @Qualifier("tagJdbcClient")
    JdbcClient tag;

    @Autowired
    @Qualifier("opsJdbcClient")
    JdbcClient ops;

    @Test
    void detectsAnomaliesAndCreatesNextPartition() throws Exception {
        tag.sql("INSERT INTO vehicle (vin, model) VALUES ('KMHXX00XXXX000001', 'GV80')").update();
        tag.sql("INSERT INTO tag (tag_id, tag_type, battery, last_seen_at) VALUES ('TAG-SILENT', 'UWB', 15, now() - interval '1 hour')").update();
        tag.sql("INSERT INTO tag_vehicle_map (tag_id, vin) VALUES ('TAG-SILENT', 'KMHXX00XXXX000001')").update();
        ops.sql("INSERT INTO if_message_log (direction, target_system, payload, status) VALUES ('OUT', 'ERP', '{}', 'FAIL')").update();

        JobExecution execution = runner.run();

        assertThat(execution.getStatus()).isEqualTo(BatchStatus.COMPLETED);
        LocalDate today = LocalDate.now(ZoneId.of("Asia/Seoul"));
        assertThat(results(today, "DAILY")).containsExactly("SILENT_TAG:WARN", "LOW_BATTERY:WARN", "IF_FAIL:WARN", "PARTITION:OK");
        assertThat(ops.sql("SELECT COUNT(*) FROM alarm WHERE source = 'batch-monitor' AND message LIKE '[일일점검]%'")
                .query(Integer.class).single()).isEqualTo(3);

        String partition = "location_history_" + YearMonth.from(today).plusMonths(1).format(DateTimeFormatter.ofPattern("yyyyMM"));
        assertThat(tag.sql("SELECT COUNT(*) FROM pg_tables WHERE tablename = ?").param(partition).query(Integer.class).single()).isEqualTo(1);

        // 같은 날 재실행 가능 + 파티션 생성 멱등
        assertThat(runner.run().getStatus()).isEqualTo(BatchStatus.COMPLETED);
    }

    @Test
    void weeklyInspectionChecksTrendsAndPlans() throws Exception {
        tag.sql("INSERT INTO tag (tag_id, tag_type, battery, last_seen_at) VALUES ('TAG-LOWBAT', 'UWB', 35, now())").update();
        ops.sql("INSERT INTO if_message_log (direction, target_system, payload, status) VALUES ('OUT', 'MESX', '{}', 'SUCCESS')").update();
        ops.sql("INSERT INTO if_message_log (direction, target_system, payload, status) VALUES ('OUT', 'MESX', '{}', 'FAIL')").update();
        ops.sql("INSERT INTO alarm (level, source, message, created_at) VALUES ('WARN', 'RD-01', 'old', NOW() - INTERVAL 10 DAY)").update();

        JobExecution execution = runner.run(InspectionPeriod.WEEKLY);

        assertThat(execution.getStatus()).isEqualTo(BatchStatus.COMPLETED);
        LocalDate today = LocalDate.now(ZoneId.of("Asia/Seoul"));
        assertThat(results(today, "WEEKLY")).containsExactly(
                "READ_TREND:OK", "BATTERY_PLAN:WARN", "IF_FAIL_RATE:WARN", "UNACKED_ALARM:WARN", "STORAGE:OK");
        assertThat(ops.sql("SELECT COUNT(*) FROM alarm WHERE source = 'batch-monitor' AND message LIKE '[주간점검]%'")
                .query(Integer.class).single()).isEqualTo(3);
    }

    private List<String> results(LocalDate date, String period) {
        return ops.sql("SELECT CONCAT(check_item, ':', result) FROM inspection_result WHERE check_date = ? AND period = ? ORDER BY id")
                .params(date, period).query(String.class).list();
    }
}
