package com.smartfactory.core;

import static org.assertj.core.api.Assertions.assertThat;
import static org.awaitility.Awaitility.await;

import com.smartfactory.common.message.Queues;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.core.ops.OutboxMapper;
import com.smartfactory.mes.ProcessResult;
import com.smartfactory.mes.ProcessResultRepository;
import com.smartfactory.mes.WorkOrder;
import com.smartfactory.mes.WorkOrderRepository;
import java.math.BigDecimal;
import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.Map;
import java.util.Properties;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.amqp.core.AmqpAdmin;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.http.HttpStatusCode;
import org.springframework.http.MediaType;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.web.client.RestClient;
import org.testcontainers.containers.JdbcDatabaseContainer;
import org.testcontainers.junit.jupiter.Container;
import org.testcontainers.junit.jupiter.Testcontainers;
import org.testcontainers.mariadb.MariaDBContainer;
import org.testcontainers.mysql.MySQLContainer;
import org.testcontainers.postgresql.PostgreSQLContainer;
import org.testcontainers.rabbitmq.RabbitMQContainer;

/**
 * DB 3종 + RabbitMQ 컨테이너로 핵심 흐름 검증: JWT 인증 → 작업지시/태그/매핑 → 태그 인식 이벤트 → 공정 In/Out → Outbox 발행.
 * 실행: gradlew test -Pintegration
 */
@org.junit.jupiter.api.Tag("integration")
@SpringBootTest(webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT,
        properties = "app.outbox.relay-interval-ms=200")
@Testcontainers(disabledWithoutDocker = true)
class CoreFlowIntegrationTest {

    @Container
    static final PostgreSQLContainer POSTGRES = new PostgreSQLContainer("postgres:16");

    @Container
    static final MySQLContainer MYSQL = new MySQLContainer("mysql:8.4");

    @Container
    static final MariaDBContainer MARIADB = new MariaDBContainer("mariadb:11");

    @Container
    static final RabbitMQContainer RABBIT = new RabbitMQContainer("rabbitmq:3-management");

    @DynamicPropertySource
    static void props(DynamicPropertyRegistry registry) {
        register(registry, "tag", POSTGRES);
        register(registry, "mes", MYSQL);
        register(registry, "ops", MARIADB);
        registry.add("spring.rabbitmq.host", RABBIT::getHost);
        registry.add("spring.rabbitmq.port", RABBIT::getAmqpPort);
        registry.add("spring.rabbitmq.username", RABBIT::getAdminUsername);
        registry.add("spring.rabbitmq.password", RABBIT::getAdminPassword);
    }

    private static void register(DynamicPropertyRegistry registry, String name, JdbcDatabaseContainer<?> db) {
        registry.add("app.datasource." + name + ".url", db::getJdbcUrl);
        registry.add("app.datasource." + name + ".username", db::getUsername);
        registry.add("app.datasource." + name + ".password", db::getPassword);
    }

    static final String VIN = "KMHXX00XXXX000001";
    static final String TAG = "TAG0000000000001";
    static final String WO = "WO-IT-0001";

    @Value("${local.server.port}")
    int port;

    @Autowired
    RabbitTemplate rabbit;

    @Autowired
    AmqpAdmin amqpAdmin;

    @Autowired
    WorkOrderRepository workOrders;

    @Autowired
    ProcessResultRepository processResults;

    @Autowired
    OutboxMapper outbox;

    @Autowired
    AlarmMapper alarms;

    @Autowired
    @org.springframework.beans.factory.annotation.Qualifier("tagJdbcClient")
    org.springframework.jdbc.core.simple.JdbcClient tagJdbc;

    RestClient http;

    @BeforeEach
    void setUp() {
        http = RestClient.builder().baseUrl("http://localhost:" + port)
                .defaultStatusHandler(HttpStatusCode::isError, (req, res) -> { })
                .build();
    }

    @Test
    void securityRulesAreEnforced() {
        assertThat(http.get().uri("/api/tags").retrieve().toBodilessEntity().getStatusCode().value()).isEqualTo(401);
        assertThat(http.post().uri("/api/auth/token").contentType(MediaType.APPLICATION_JSON)
                .body(Map.of("username", "admin", "password", "wrong")).retrieve().toBodilessEntity()
                .getStatusCode().value()).isEqualTo(401);

        String operator = token("operator", "operator1234!");
        assertThat(http.post().uri("/api/tags").header("Authorization", "Bearer " + operator)
                .contentType(MediaType.APPLICATION_JSON).body(Map.of("tagId", "TAG-X", "tagType", "UWB"))
                .retrieve().toBodilessEntity().getStatusCode().value()).isEqualTo(403);
        assertThat(http.get().uri("/api/tags").header("Authorization", "Bearer " + operator)
                .retrieve().toBodilessEntity().getStatusCode().value()).isEqualTo(200);
        assertThat(alarms.countUnacknowledged()).isZero();
    }

    @Test
    void tagReadsDriveProcessResultsAndOutbox() {
        String admin = "Bearer " + token("admin", "admin1234!");
        assertThat(post(admin, "/api/work-orders",
                Map.of("woNo", WO, "vin", VIN, "model", "GV80", "planDate", LocalDate.now().toString()))).isEqualTo(201);
        assertThat(post(admin, "/api/tags", Map.of("tagId", TAG, "tagType", "UWB", "battery", 80))).isEqualTo(201);
        assertThat(post(admin, "/api/tags/" + TAG + "/map", Map.of("vin", VIN))).isLessThan(300);
        assertThat(post(admin, "/api/tags/" + TAG + "/map", Map.of("vin", VIN))).isEqualTo(409);

        Instant t = Instant.now();
        send(50, t);                    // BODY In
        send(60, t.plusSeconds(1));     // 같은 구역: 변화 없음
        send(150, t.plusSeconds(2));    // BODY Out → PAINT In
        await().atMost(Duration.ofSeconds(20)).until(() -> processResults.findAll().size() == 2);
        // 나머지 공정 통과 후 구역 밖(x>400) → INSP Out → 작업지시 완료
        send(250, t.plusSeconds(3));
        send(350, t.plusSeconds(4));
        send(410, t.plusSeconds(5));

        await().atMost(Duration.ofSeconds(20)).untilAsserted(() -> {
            assertThat(workOrders.findById(WO)).get().extracting(WorkOrder::getStatus)
                    .isEqualTo(WorkOrder.Status.COMPLETED);
            List<ProcessResult> results = processResults.findAll();
            assertThat(results).hasSize(4).allSatisfy(r -> assertThat(r.getOutTime()).isNotNull());
            assertThat(outbox.countUnpublished()).isZero();
            // 작업 완료 차량이 라인을 벗어나면 태그 회수
            assertThat(tagJdbc.sql("SELECT COUNT(*) FROM tag_vehicle_map WHERE tag_id = ? AND unmapped_at IS NULL")
                    .param(TAG).query(Integer.class).single()).isZero();
            Properties q = amqpAdmin.getQueueProperties(Queues.EAI_PROCESS_COMPLETED);
            assertThat(q.get(org.springframework.amqp.rabbit.core.RabbitAdmin.QUEUE_MESSAGE_COUNT)).hasToString("4");
        });

        Map<String, Object> location = http.get().uri("/api/vehicles/{vin}/location", VIN).header("Authorization", admin)
                .retrieve().body(new org.springframework.core.ParameterizedTypeReference<Map<String, Object>>() { });
        assertThat(location).containsEntry("vin", VIN).containsEntry("currentZoneId", null);
    }

    private void send(double x, Instant at) {
        rabbit.convertAndSend(Queues.EXCHANGE, Queues.TAG_READ,
                new TagReadEvent("RD-01", TAG, -50, BigDecimal.valueOf(x), BigDecimal.valueOf(25), at));
    }

    private int post(String auth, String uri, Map<String, ?> body) {
        return http.post().uri(uri).header("Authorization", auth).contentType(MediaType.APPLICATION_JSON).body(body)
                .retrieve().toBodilessEntity().getStatusCode().value();
    }

    private String token(String username, String password) {
        Map<?, ?> res = http.post().uri("/api/auth/token").contentType(MediaType.APPLICATION_JSON)
                .body(Map.of("username", username, "password", password)).retrieve().body(Map.class);
        return (String) res.get("accessToken");
    }
}
