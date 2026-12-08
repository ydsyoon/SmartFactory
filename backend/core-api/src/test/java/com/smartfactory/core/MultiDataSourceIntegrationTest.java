package com.smartfactory.core;

import static org.assertj.core.api.Assertions.assertThat;

import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.core.tag.Tag;
import com.smartfactory.core.tag.TagRepository;
import com.smartfactory.mes.WorkOrder;
import com.smartfactory.mes.WorkOrderRepository;
import java.time.LocalDate;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.testcontainers.containers.JdbcDatabaseContainer;
import org.testcontainers.junit.jupiter.Container;
import org.testcontainers.junit.jupiter.Testcontainers;
import org.testcontainers.mariadb.MariaDBContainer;
import org.testcontainers.mysql.MySQLContainer;
import org.testcontainers.postgresql.PostgreSQLContainer;

/** DB 3종 + DB별 Flyway 마이그레이션 + JPA/MyBatis 연결 검증. 실행: gradlew test -Pintegration */
@org.junit.jupiter.api.Tag("integration")
@SpringBootTest
@Testcontainers(disabledWithoutDocker = true)
class MultiDataSourceIntegrationTest {

    @Container
    static final PostgreSQLContainer POSTGRES = new PostgreSQLContainer("postgres:16");

    @Container
    static final MySQLContainer MYSQL = new MySQLContainer("mysql:8.4");

    @Container
    static final MariaDBContainer MARIADB = new MariaDBContainer("mariadb:11");

    @DynamicPropertySource
    static void datasources(DynamicPropertyRegistry registry) {
        register(registry, "tag", POSTGRES);
        register(registry, "mes", MYSQL);
        register(registry, "ops", MARIADB);
    }

    private static void register(DynamicPropertyRegistry registry, String name, JdbcDatabaseContainer<?> db) {
        registry.add("app.datasource." + name + ".url", db::getJdbcUrl);
        registry.add("app.datasource." + name + ".username", db::getUsername);
        registry.add("app.datasource." + name + ".password", db::getPassword);
    }

    @Autowired
    TagRepository tagRepository;

    @Autowired
    WorkOrderRepository workOrderRepository;

    @Autowired
    AlarmMapper alarmMapper;

    @Test
    void eachDatabaseIsMigratedAndReachable() {
        tagRepository.save(new Tag("TAG0000000000001", Tag.Type.UWB));
        workOrderRepository.save(new WorkOrder("WO-0001", "KMHXX00XXXX000001", "GV80", LocalDate.now()));

        assertThat(tagRepository.findById("TAG0000000000001")).isPresent();
        assertThat(workOrderRepository.findById("WO-0001")).isPresent();
        assertThat(alarmMapper.countUnacknowledged()).isZero();
    }
}
