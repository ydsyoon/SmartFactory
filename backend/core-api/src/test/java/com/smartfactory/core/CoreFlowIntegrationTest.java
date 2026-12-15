package com.smartfactory.core;

import static org.assertj.core.api.Assertions.assertThat;
import static org.awaitility.Awaitility.await;

import com.smartfactory.common.message.EquipmentStatusEvent;
import com.smartfactory.common.message.InspectionJudgedEvent;
import com.smartfactory.common.message.Queues;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.core.ops.OutboxMapper;
import com.smartfactory.mes.MesService;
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

@org.junit.jupiter.api.Tag("integration")
@SpringBootTest(webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT,
        properties = {"app.outbox.relay-interval-ms=200",
                "app.security.jwt-secret=" + CoreFlowIntegrationTest.JWT_SECRET,
                "app.security.admin-password=" + CoreFlowIntegrationTest.ADMIN_PASSWORD,
                "app.security.operator-password=" + CoreFlowIntegrationTest.OPERATOR_PASSWORD,
                "app.alert.webhook-token=" + CoreFlowIntegrationTest.WEBHOOK_TOKEN})
@Testcontainers(disabledWithoutDocker = true)
class CoreFlowIntegrationTest {

    static final String JWT_SECRET = "integration-test-jwt-secret-0123456789abcdef";
    static final String ADMIN_PASSWORD = "it-Admin-Passw0rd!";
    static final String OPERATOR_PASSWORD = "it-Operator-Passw0rd!";
    static final String WEBHOOK_TOKEN = "integration-test-webhook-token";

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

        String operator = token("operator", OPERATOR_PASSWORD);
        assertThat(http.post().uri("/api/tags").header("Authorization", "Bearer " + operator)
                .contentType(MediaType.APPLICATION_JSON).body(Map.of("tagId", "TAG-X", "tagType", "UWB"))
                .retrieve().toBodilessEntity().getStatusCode().value()).isEqualTo(403);
        assertThat(http.get().uri("/api/tags").header("Authorization", "Bearer " + operator)
                .retrieve().toBodilessEntity().getStatusCode().value()).isEqualTo(200);
        assertThat(alarms.countUnacknowledged()).isZero();
    }

    @Test
    void tagReadsDriveProcessResultsAndOutbox() {
        String admin = "Bearer " + token("admin", ADMIN_PASSWORD);
        assertThat(post(admin, "/api/work-orders",
                Map.of("woNo", WO, "vin", VIN, "model", "GV80", "planDate", LocalDate.now().toString()))).isEqualTo(201);
        assertThat(post(admin, "/api/tags", Map.of("tagId", TAG, "tagType", "UWB", "battery", 80))).isEqualTo(201);
        assertThat(post(admin, "/api/tags/" + TAG + "/map", Map.of("vin", VIN))).isLessThan(300);
        assertThat(post(admin, "/api/tags/" + TAG + "/map", Map.of("vin", VIN))).isEqualTo(409);

        long queuedBefore = eaiQueued();
        Instant t = Instant.now();
        send(TAG, 50, 25, t);
        send(TAG, 60, 25, t.plusSeconds(1));
        send(TAG, 150, 25, t.plusSeconds(2));
        await().atMost(Duration.ofSeconds(20)).until(() -> results(WO).size() == 2);
        send(TAG, 250, 25, t.plusSeconds(3));
        send(TAG, 350, 25, t.plusSeconds(4));
        send(TAG, 410, 25, t.plusSeconds(5));

        await().atMost(Duration.ofSeconds(20)).untilAsserted(() -> {
            assertThat(workOrders.findById(WO)).get().extracting(WorkOrder::getStatus)
                    .isEqualTo(WorkOrder.Status.COMPLETED);
            assertThat(results(WO)).hasSize(4).allSatisfy(r -> assertThat(r.getOutTime()).isNotNull());
            assertThat(outbox.countUnpublished()).isZero();
            assertThat(tagJdbc.sql("SELECT COUNT(*) FROM tag_vehicle_map WHERE tag_id = ? AND unmapped_at IS NULL")
                    .param(TAG).query(Integer.class).single()).isZero();
            assertThat(eaiQueued()).isEqualTo(queuedBefore + 4);
        });

        Map<String, Object> location = http.get().uri("/api/vehicles/{vin}/location", VIN).header("Authorization", admin)
                .retrieve().body(new org.springframework.core.ParameterizedTypeReference<Map<String, Object>>() { });
        assertThat(location).containsEntry("vin", VIN).containsEntry("currentZoneId", null);
    }

    @Test
    void inspectionNgIsRepairedReinspectedAndShipped() {
        String vin = "KMHNG00XXXX000002";
        String tag = "TAG0000000000002";
        String wo = "WO-IT-0002";
        String admin = "Bearer " + token("admin", ADMIN_PASSWORD);
        assertThat(post(admin, "/api/work-orders",
                Map.of("woNo", wo, "vin", vin, "model", "IONIQ9", "planDate", LocalDate.now().toString()))).isEqualTo(201);
        assertThat(post(admin, "/api/tags", Map.of("tagId", tag, "tagType", "UWB", "battery", 80))).isEqualTo(201);
        assertThat(post(admin, "/api/tags/" + tag + "/map", Map.of("vin", vin))).isLessThan(300);
        long queuedBefore = eaiQueued();

        Instant t = Instant.now();
        assertThat(post(admin, "/api/process-results/judge", Map.of("vin", vin, "result", "OK"))).isEqualTo(409);
        send(tag, 350, 25, t);
        await().atMost(Duration.ofSeconds(20)).until(() -> results(wo).size() == 1);
        assertThat(post(admin, "/api/process-results/judge", Map.of("vin", vin, "result", "NG"))).isEqualTo(400);
        assertThat(post(admin, "/api/process-results/judge",
                Map.of("vin", vin, "result", "NG", "defectCode", "PT01"))).isEqualTo(200);

        rabbit.convertAndSend(Queues.EXCHANGE, Queues.TERMINAL_JUDGE,
                new InspectionJudgedEvent("PDA-01", vin, "OK", null, Instant.now()));
        await().atMost(Duration.ofSeconds(20)).untilAsserted(() -> assertThat(alarms.findRecent("N", 10))
                .anySatisfy(a -> assertThat(a.source()).isEqualTo("PDA-01")));
        alarms.findRecent("N", 10).forEach(a -> alarms.acknowledge(a.alarmId()));

        send(tag, 350, 65, t.plusSeconds(10));
        send(tag, 350, 25, t.plusSeconds(20));
        await().atMost(Duration.ofSeconds(20)).until(() -> results(wo).size() == 3);
        assertThat(workOrders.findById(wo)).get().extracting(WorkOrder::getStatus)
                .isEqualTo(WorkOrder.Status.IN_PROGRESS);

        rabbit.convertAndSend(Queues.EXCHANGE, Queues.TERMINAL_JUDGE,
                new InspectionJudgedEvent("PDA-01", vin, "OK", null, Instant.now()));
        await().atMost(Duration.ofSeconds(20)).until(() -> results(wo).stream()
                .anyMatch(r -> r.getOutTime() == null && MesService.RESULT_OK.equals(r.getResult())));
        send(tag, 410, 25, t.plusSeconds(30));

        await().atMost(Duration.ofSeconds(20)).untilAsserted(() -> {
            assertThat(workOrders.findById(wo)).get().extracting(WorkOrder::getStatus)
                    .isEqualTo(WorkOrder.Status.COMPLETED);
            assertThat(results(wo)).extracting(r -> r.getProcessCode() + ":" + r.getResult())
                    .containsExactly("INSP:NG", "REPAIR:OK", "INSP:OK");
            assertThat(outbox.countUnpublished()).isZero();
            assertThat(eaiQueued()).isEqualTo(queuedBefore + 3);
        });

        List<Map<String, Object>> defects = getList(admin, "/api/defects");
        assertThat(defects).anySatisfy(d -> {
            assertThat(d).containsEntry("vin", vin).containsEntry("defectCode", "PT01").containsEntry("status", "REPAIRED");
            assertThat(d.get("repairedAt")).isNotNull();
        });
        assertThat(getList(admin, "/api/inventories")).anySatisfy(i -> assertThat(i).containsEntry("vin", vin));

        assertThat(post(admin, "/api/inventories/" + vin + "/ship", Map.of())).isEqualTo(200);
        assertThat(workOrders.findById(wo)).get().extracting(WorkOrder::getStatus).isEqualTo(WorkOrder.Status.SHIPPED);
        assertThat(getList(admin, "/api/inventories")).noneSatisfy(i -> assertThat(i).containsEntry("vin", vin));
        assertThat(post(admin, "/api/inventories/" + vin + "/ship", Map.of())).isEqualTo(404);

        Map<String, Object> quality = http.get().uri("/api/kpi/quality").header("Authorization", admin).retrieve()
                .body(new org.springframework.core.ParameterizedTypeReference<Map<String, Object>>() { });
        assertThat(((Number) quality.get("ngCount")).intValue()).isGreaterThanOrEqualTo(1);
        assertThat(((Number) quality.get("repaired")).intValue()).isGreaterThanOrEqualTo(1);
        assertThat(getList(admin, "/api/kpi/dwell")).extracting(d -> d.get("processCode")).contains("INSP", "REPAIR");
    }

    @Test
    void alertmanagerWebhookRegistersAlarm() {
        Map<String, Object> payload = Map.of("status", "firing", "alerts", List.of(Map.of(
                "status", "firing",
                "labels", Map.of("alertname", "GatewayNakRatioHigh", "severity", "critical"),
                "annotations", Map.of("summary", "NAK 비율 5% 초과"))));
        assertThat(post("Bearer wrong-token", "/api/alerts/webhook", payload)).isEqualTo(401);
        assertThat(post("Bearer " + WEBHOOK_TOKEN, "/api/alerts/webhook", payload)).isEqualTo(200);

        List<AlarmMapper.Alarm> recent = alarms.findRecent("N", 10);
        assertThat(recent).anySatisfy(a -> {
            assertThat(a.source()).isEqualTo("PROMETHEUS");
            assertThat(a.level()).isEqualTo("CRITICAL");
            assertThat(a.message()).contains("GatewayNakRatioHigh");
        });
        recent.forEach(a -> alarms.acknowledge(a.alarmId()));
    }

    @Test
    @SuppressWarnings("unchecked")
    void twinStreamsDeltasAndGatesCommandsWithFourEyes() {
        String admin = "Bearer " + token("admin", ADMIN_PASSWORD);
        String operator = "Bearer " + token("operator", OPERATOR_PASSWORD);
        rabbit.convertAndSend(Queues.EXCHANGE, Queues.EQUIPMENT_STATUS,
                new EquipmentStatusEvent("EQ-INSP-01", 1, 10, Instant.now()));

        await().atMost(Duration.ofSeconds(20)).untilAsserted(() -> {
            Map<String, Object> snapshot = getMap(operator, "/api/twin/snapshot");
            List<Map<String, Object>> entities = (List<Map<String, Object>>) snapshot.get("entities");
            assertThat(entities).anySatisfy(e -> assertThat(e).containsEntry("entityId", "equipment:EQ-INSP-01"));
        });
        Map<String, Object> model = getMap(operator, "/api/twin/model");
        assertThat(model).containsEntry("schemaVersion", "twin/1").containsEntry("deltaTopic", "/topic/twin/delta");
        assertThat((List<?>) model.get("zones")).hasSize(5);
        Map<String, Object> page = getMap(operator, "/api/twin/delta?from=1&limit=10");
        assertThat((List<?>) page.get("frames")).isNotEmpty();

        Map<String, Object> cmd = http.post().uri("/api/twin/commands").header("Authorization", operator)
                .contentType(MediaType.APPLICATION_JSON)
                .body(Map.of("equipId", "EQ-INSP-01", "command", "LAMP_ON", "reason", "IT"))
                .retrieve().body(new org.springframework.core.ParameterizedTypeReference<Map<String, Object>>() { });
        assertThat(cmd).containsEntry("status", "PENDING");
        String approve = "/api/twin/commands/" + cmd.get("id") + "/approve";
        assertThat(post(operator, approve, Map.of())).isEqualTo(403);
        assertThat(post(admin, "/api/twin/commands", Map.of("equipId", "EQ-NOPE", "command", "LAMP_ON"))).isEqualTo(400);
        assertThat(post(admin, approve, Map.of())).isEqualTo(200);
        assertThat(post(admin, approve, Map.of())).isEqualTo(409);
        assertThat(getList(operator, "/api/twin/commands"))
                .anySatisfy(c -> assertThat(c).containsEntry("id", cmd.get("id")).containsEntry("status", "EXECUTED"));
    }

    private Map<String, Object> getMap(String auth, String uri) {
        return http.get().uri(uri).header("Authorization", auth).retrieve()
                .body(new org.springframework.core.ParameterizedTypeReference<Map<String, Object>>() { });
    }

    private List<ProcessResult> results(String woNo) {
        return processResults.findAll().stream().filter(r -> woNo.equals(r.getWoNo()))
                .sorted(java.util.Comparator.comparing(ProcessResult::getInTime)).toList();
    }

    private long eaiQueued() {
        Properties q = amqpAdmin.getQueueProperties(Queues.EAI_PROCESS_COMPLETED);
        return q == null ? 0 : ((Number) q.get(org.springframework.amqp.rabbit.core.RabbitAdmin.QUEUE_MESSAGE_COUNT)).longValue();
    }

    private List<Map<String, Object>> getList(String auth, String uri) {
        return http.get().uri(uri).header("Authorization", auth).retrieve()
                .body(new org.springframework.core.ParameterizedTypeReference<List<Map<String, Object>>>() { });
    }

    private void send(String tagId, double x, double y, Instant at) {
        rabbit.convertAndSend(Queues.EXCHANGE, Queues.TAG_READ,
                new TagReadEvent("RD-01", tagId, -50, BigDecimal.valueOf(x), BigDecimal.valueOf(y), at));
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
