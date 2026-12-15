package com.smartfactory.core.twin;

import com.smartfactory.common.message.PlcCommandEvent;
import com.smartfactory.common.message.Queues;
import com.smartfactory.core.ops.AuditLogMapper;
import com.smartfactory.core.twin.TwinHub.Change;
import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Iterator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.NoSuchElementException;
import java.util.UUID;
import org.springframework.amqp.AmqpException;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.http.HttpStatus;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;
import org.springframework.web.server.ResponseStatusException;

@Service
public class TwinCommandService {

    public static final String PENDING = "PENDING";
    public static final String EXECUTED = "EXECUTED";
    public static final String REJECTED = "REJECTED";
    public static final String EXPIRED = "EXPIRED";
    public static final String FAILED = "FAILED";

    public enum Kind {
        LAMP_ON(40010, 1, "NG 경광등 점등"),
        LAMP_OFF(40010, 0, "NG 경광등 소등");

        public final int register;
        public final int value;
        public final String label;

        Kind(int register, int value, String label) {
            this.register = register;
            this.value = value;
            this.label = label;
        }
    }

    public record KindView(String command, int register, int value, String label) {
    }

    public record CommandView(String id, String equipId, String command, int register, int value, String reason,
                              String status, String requestedBy, Instant requestedAt, Instant expiresAt,
                              String decidedBy, Instant decidedAt, String detail) {
    }

    private static final class Cmd {
        final String id;
        final String equipId;
        final Kind kind;
        final String reason;
        final String requestedBy;
        final Instant requestedAt;
        final Instant expiresAt;
        String status = PENDING;
        String decidedBy;
        Instant decidedAt;
        String detail;

        Cmd(String id, String equipId, Kind kind, String reason, String requestedBy, Instant requestedAt,
            Instant expiresAt) {
            this.id = id;
            this.equipId = equipId;
            this.kind = kind;
            this.reason = reason;
            this.requestedBy = requestedBy;
            this.requestedAt = requestedAt;
            this.expiresAt = expiresAt;
        }

        CommandView view() {
            return new CommandView(id, equipId, kind.name(), kind.register, kind.value, reason, status, requestedBy,
                    requestedAt, expiresAt, decidedBy, decidedAt, detail);
        }
    }

    private final TwinHub hub;
    private final RabbitTemplate rabbit;
    private final AuditLogMapper audit;
    private final TwinProperties props;
    private final Map<String, Cmd> commands = new LinkedHashMap<>();

    public TwinCommandService(TwinHub hub, RabbitTemplate rabbit, AuditLogMapper audit, TwinProperties props) {
        this.hub = hub;
        this.rabbit = rabbit;
        this.audit = audit;
        this.props = props;
    }

    public static List<KindView> catalog() {
        return Arrays.stream(Kind.values()).map(k -> new KindView(k.name(), k.register, k.value, k.label)).toList();
    }

    public synchronized CommandView request(String equipId, String command, String reason, String user, String ip) {
        Kind kind = parse(command);
        if (equipId == null || hub.entity(equipmentEntity(equipId)).isEmpty()) {
            throw new IllegalArgumentException("트윈에 존재하지 않는 설비입니다: " + equipId);
        }
        Instant now = hub.now();
        Cmd cmd = new Cmd(UUID.randomUUID().toString(), equipId, kind, reason == null ? "" : reason, user, now,
                now.plusSeconds(props.commandTtlSeconds()));
        audit.insert(user, "TWIN_CMD_REQUEST", target(cmd), ip);
        commands.put(cmd.id, cmd);
        trim();
        publish(cmd);
        return cmd.view();
    }

    public synchronized CommandView approve(String id, String user, String ip) {
        Cmd cmd = pending(id);
        if (cmd.requestedBy.equals(user)) {
            throw new ResponseStatusException(HttpStatus.FORBIDDEN, "요청자 본인은 승인할 수 없습니다(2인 승인).");
        }
        String blocked = interlock(cmd);
        if (blocked != null) {
            cmd.detail = blocked;
            audit.insert(user, "TWIN_CMD_INTERLOCK", target(cmd) + " " + blocked, ip);
            publish(cmd);
            throw new IllegalStateException("인터록: " + blocked);
        }
        audit.insert(user, "TWIN_CMD_APPROVE", target(cmd), ip);
        cmd.decidedBy = user;
        cmd.decidedAt = hub.now();
        try {
            rabbit.convertAndSend(Queues.EXCHANGE, Queues.PLC_COMMAND, new PlcCommandEvent(cmd.equipId,
                    cmd.kind.register, cmd.kind.value, "twin " + cmd.id + " " + cmd.requestedBy + "/" + user));
            cmd.status = EXECUTED;
            cmd.detail = "PLC 명령 발행";
        } catch (AmqpException e) {
            cmd.status = FAILED;
            cmd.detail = "발행 실패: " + e.getMessage();
        }
        publish(cmd);
        return cmd.view();
    }

    public synchronized CommandView reject(String id, String user, String reason, String ip) {
        Cmd cmd = pending(id);
        audit.insert(user, "TWIN_CMD_REJECT", target(cmd), ip);
        cmd.status = REJECTED;
        cmd.decidedBy = user;
        cmd.decidedAt = hub.now();
        cmd.detail = reason == null || reason.isBlank() ? "반려" : reason;
        publish(cmd);
        return cmd.view();
    }

    public synchronized List<CommandView> list() {
        List<CommandView> out = new ArrayList<>(commands.values().stream().map(Cmd::view).toList());
        java.util.Collections.reverse(out);
        return out;
    }

    @Scheduled(fixedDelay = 10_000, initialDelay = 10_000)
    public synchronized void expire() {
        Instant now = hub.now();
        for (Cmd cmd : commands.values()) {
            if (PENDING.equals(cmd.status) && now.isAfter(cmd.expiresAt)) {
                cmd.status = EXPIRED;
                cmd.decidedAt = now;
                cmd.detail = "승인 대기 시간 초과";
                publish(cmd);
            }
        }
    }

    private Cmd pending(String id) {
        Cmd cmd = commands.get(id);
        if (cmd == null) {
            throw new NoSuchElementException("명령 없음: " + id);
        }
        if (PENDING.equals(cmd.status) && hub.now().isAfter(cmd.expiresAt)) {
            cmd.status = EXPIRED;
            cmd.decidedAt = hub.now();
            cmd.detail = "승인 대기 시간 초과";
            publish(cmd);
        }
        if (!PENDING.equals(cmd.status)) {
            throw new IllegalStateException("이미 처리된 명령입니다: " + cmd.status);
        }
        return cmd;
    }

    private String interlock(Cmd cmd) {
        var entity = hub.entity(equipmentEntity(cmd.equipId)).orElse(null);
        if (entity == null) {
            return "설비가 트윈에서 사라졌습니다";
        }
        var status = entity.prop("status").orElse(null);
        if (status == null) {
            return "설비 상태 미수신";
        }
        if (!TwinHub.GOOD.equals(status.quality())) {
            return "설비 데이터 품질 " + status.quality();
        }
        long age = Duration.between(entity.sourceTs(), hub.now()).toSeconds();
        if (age > props.equipmentFreshSeconds()) {
            return "설비 데이터 STALE(" + age + "s)";
        }
        return null;
    }

    private void publish(Cmd cmd) {
        String id = "command:" + cmd.id;
        Instant ts = cmd.decidedAt != null ? cmd.decidedAt : cmd.requestedAt;
        List<Change> changes = new ArrayList<>();
        changes.add(new Change(id, TwinHub.COMMAND, "equipId", cmd.equipId, ts, TwinHub.GOOD));
        changes.add(new Change(id, TwinHub.COMMAND, "command", cmd.kind.name(), ts, TwinHub.GOOD));
        changes.add(new Change(id, TwinHub.COMMAND, "status", cmd.status, ts, TwinHub.GOOD));
        changes.add(new Change(id, TwinHub.COMMAND, "requestedBy", cmd.requestedBy, ts, TwinHub.GOOD));
        if (cmd.decidedBy != null) {
            changes.add(new Change(id, TwinHub.COMMAND, "decidedBy", cmd.decidedBy, ts, TwinHub.GOOD));
        }
        if (cmd.detail != null) {
            changes.add(new Change(id, TwinHub.COMMAND, "detail", cmd.detail, ts, TwinHub.GOOD));
        }
        hub.apply("command", changes);
    }

    private void trim() {
        Iterator<Cmd> it = commands.values().iterator();
        while (commands.size() > props.commandHistory() && it.hasNext()) {
            Cmd c = it.next();
            if (!PENDING.equals(c.status)) {
                it.remove();
                hub.apply("command", List.of(Change.removed("command:" + c.id, TwinHub.COMMAND)));
            }
        }
    }

    private static Kind parse(String command) {
        try {
            return Kind.valueOf(command);
        } catch (RuntimeException e) {
            throw new IllegalArgumentException("허용되지 않은 명령입니다: " + command);
        }
    }

    static String equipmentEntity(String equipId) {
        return "equipment:" + equipId;
    }

    private static String target(Cmd cmd) {
        return cmd.id + " " + cmd.equipId + " " + cmd.kind.name();
    }
}
