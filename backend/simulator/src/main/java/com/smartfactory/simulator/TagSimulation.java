package com.smartfactory.simulator;

import com.smartfactory.common.protocol.TagFrame;
import io.netty.channel.EventLoopGroup;
import jakarta.annotation.PreDestroy;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Instant;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.ThreadLocalRandom;
import java.util.concurrent.TimeUnit;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.stereotype.Component;

@Component
public class TagSimulation implements ApplicationRunner {

    private static final Logger log = LoggerFactory.getLogger(TagSimulation.class);
    private static final long SENSOR_INTERVAL_SECONDS = 15;
    private static final double OVERHEAT_PROBABILITY = 0.03;
    private static final long REGISTER_RETRY_MS = 10_000;

    private final SimulatorProperties props;
    private final VehicleFleet fleet;
    private final CoreApiBootstrap bootstrap;
    private final Map<String, ReaderClient> readers = new LinkedHashMap<>();
    private final LineScenario scenario;
    private ReaderClient terminal;
    private final ScheduledExecutorService scheduler = Executors.newSingleThreadScheduledExecutor();
    private final ExecutorService registrar = Executors.newSingleThreadExecutor();
    private EventLoopGroup group;
    private long sent;
    private long completed;
    private long ngTotal;
    private int registering;
    private long registerRetryAt;

    public TagSimulation(SimulatorProperties props, VehicleFleet fleet, CoreApiBootstrap bootstrap) {
        this.props = props;
        this.fleet = fleet;
        this.bootstrap = bootstrap;
        this.scenario = new LineScenario(props.readerCount(), props.speed() * props.readIntervalMs() / 1000.0,
                props.ngProbability(), props.judgeDelayTicks(), props.repairTicks(),
                () -> ThreadLocalRandom.current().nextDouble());
    }

    @Override
    public void run(ApplicationArguments args) {
        if (props.bootstrap().enabled()) {
            bootstrap.run();
        }
        group = ReaderClient.newGroup();
        for (int i = 1; i <= props.readerCount(); i++) {
            addReader(String.format("RD-%02d", i));
        }
        addReader(LineScenario.REPAIR_READER);
        terminal = new ReaderClient(props.terminalId(), props.gatewayHost(), props.gatewayPort(), group);
        terminal.connect();
        scheduler.scheduleAtFixedRate(this::safeTick, 2000, props.readIntervalMs(), TimeUnit.MILLISECONDS);
        scheduler.scheduleAtFixedRate(this::heartbeat, props.heartbeatSeconds(), props.heartbeatSeconds(), TimeUnit.SECONDS);
        scheduler.scheduleAtFixedRate(this::report, 10, 10, TimeUnit.SECONDS);
        scheduler.scheduleAtFixedRate(this::safeSensorStatus, 5, SENSOR_INTERVAL_SECONDS, TimeUnit.SECONDS);
    }

    private void addReader(String readerId) {
        ReaderClient reader = new ReaderClient(readerId, props.gatewayHost(), props.gatewayPort(), group);
        readers.put(readerId, reader);
        reader.connect();
    }

    private void safeTick() {
        try {
            tick();
        } catch (RuntimeException e) {
            log.error("시뮬레이션 tick 오류", e);
        }
    }

    void tick() {
        ThreadLocalRandom rnd = ThreadLocalRandom.current();
        Instant now = Instant.now();
        scenario.tick(fleet.vehicles(), new LineScenario.Sink() {
            @Override
            public void read(String readerId, VehicleFleet.Vehicle v) {
                ReaderClient reader = readers.get(readerId);
                TagFrame.TagRead read = new TagFrame.TagRead(readerId, v.tagId(), -40 - rnd.nextInt(40),
                        BigDecimal.valueOf(Math.min(v.x, 9999)).setScale(2, RoundingMode.HALF_UP),
                        BigDecimal.valueOf(v.y() + rnd.nextDouble(-0.5, 0.5)).setScale(2, RoundingMode.HALF_UP),
                        now);
                if (reader != null && reader.send(TagFrame.encodeTagRead(read))) {
                    sent++;
                }
            }

            @Override
            public void judge(VehicleFleet.Vehicle v, String result, String defectCode) {
                if ("NG".equals(result)) {
                    ngTotal++;
                }
                boolean ok = terminal.send(TagFrame.encodeJudgement(
                        new TagFrame.Judgement(props.terminalId(), v.vin(), result, defectCode, now)));
                log.info("[{}] 검사 판정 {} {}{}{}", props.terminalId(), v.vin(), result,
                        defectCode == null ? "" : " " + defectCode, ok ? "" : " (미송신: 단말 미연결)");
            }
        });
        replenish();
    }

    private void replenish() {
        completed += fleet.removeFinished();
        if (System.currentTimeMillis() < registerRetryAt) {
            return;
        }
        while (fleet.vehicles().size() + registering < props.vehicleCount()) {
            VehicleFleet.Vehicle v = fleet.create();
            if (!props.bootstrap().enabled()) {
                launch(v);
                continue;
            }
            registering++;
            registrar.execute(() -> {
                RuntimeException error = null;
                try {
                    bootstrap.register(v);
                } catch (RuntimeException e) {
                    error = e;
                }
                RuntimeException failure = error;
                if (scheduler.isShutdown()) {
                    return;
                }
                scheduler.execute(() -> {
                    registering--;
                    if (failure == null) {
                        launch(v);
                    } else {
                        registerRetryAt = System.currentTimeMillis() + REGISTER_RETRY_MS;
                        log.warn("신규 차량 등록 실패 {} ({}초 후 재시도): {}", v.vin(), REGISTER_RETRY_MS / 1000,
                                failure.toString());
                    }
                });
            });
        }
    }

    private void launch(VehicleFleet.Vehicle v) {
        fleet.add(v);
        log.info("신규 차량 투입 {} {} tag={}", v.vin(), v.model(), v.tagId());
    }

    private void safeSensorStatus() {
        try {
            sensorStatus();
        } catch (RuntimeException e) {
            log.error("센서 상태 송신 오류", e);
        }
    }

    void sensorStatus() {
        ThreadLocalRandom rnd = ThreadLocalRandom.current();
        Instant now = Instant.now();
        for (VehicleFleet.Vehicle v : fleet.vehicles()) {
            if (!v.onLine()) {
                continue;
            }
            v.battery = Math.max(5, v.battery - rnd.nextInt(0, 2));
            double temp = rnd.nextDouble() < OVERHEAT_PROBABILITY ? rnd.nextDouble(61, 70) : rnd.nextDouble(25, 35);
            int zone = Math.min(props.readerCount(), (int) (v.x / 100) + 1);
            ReaderClient reader = readers.get(String.format("RD-%02d", zone));
            if (reader != null) {
                reader.send(TagFrame.encodeTagStatus(new TagFrame.TagStatus(reader.readerId, v.tagId(), v.battery,
                        BigDecimal.valueOf(temp).setScale(1, RoundingMode.HALF_UP), now)));
            }
        }
    }

    private void heartbeat() {
        readers.values().forEach(r -> r.send(TagFrame.encodeHeartbeat(r.readerId)));
        terminal.send(TagFrame.encodeHeartbeat(terminal.readerId));
    }

    private void report() {
        long acks = readers.values().stream().mapToLong(r -> r.acks.get()).sum() + terminal.acks.get();
        long naks = readers.values().stream().mapToLong(r -> r.naks.get()).sum() + terminal.naks.get();
        long ng = ngTotal;
        log.info("송신 {}건, ACK {}, NAK {}, 검사 NG {}건, 라인 통과 {}대", sent, acks, naks, ng, completed);
    }

    @PreDestroy
    public void stop() {
        scheduler.shutdownNow();
        registrar.shutdownNow();
        readers.values().forEach(ReaderClient::stop);
        if (terminal != null) {
            terminal.stop();
        }
        if (group != null) {
            group.shutdownGracefully(0, 1, TimeUnit.SECONDS);
        }
    }
}
