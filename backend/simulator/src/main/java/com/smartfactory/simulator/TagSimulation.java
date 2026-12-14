package com.smartfactory.simulator;

import com.smartfactory.common.protocol.TagFrame;
import io.netty.channel.EventLoopGroup;
import jakarta.annotation.PreDestroy;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Instant;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.ThreadLocalRandom;
import java.util.concurrent.TimeUnit;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.stereotype.Component;

/**
 * 시나리오: 차량이 x 축(0→420m)으로 이동. 구역 폭 100m 마다 리더 1대(RD-01~04)가 태그를 인식해 전문 송신.
 * 검사 구역에서 작업자 단말(PDA)이 판정(JD 전문)을 보내고, NG 차량은 수리 구역(RD-05)을 거쳐 재검사한다.
 * x>400 이면 공정 구역 밖 → core-api 가 최종 공정(INSP) Out 및 작업지시 완료 처리. 상세 흐름은 {@link LineScenario}.
 */
@Component
public class TagSimulation implements ApplicationRunner {

    private static final Logger log = LoggerFactory.getLogger(TagSimulation.class);
    private static final long SENSOR_INTERVAL_SECONDS = 15;
    private static final double OVERHEAT_PROBABILITY = 0.03;

    private final SimulatorProperties props;
    private final VehicleFleet fleet;
    private final CoreApiBootstrap bootstrap;
    private final Map<String, ReaderClient> readers = new LinkedHashMap<>();
    private final LineScenario scenario;
    private ReaderClient terminal;
    private final ScheduledExecutorService scheduler = Executors.newSingleThreadScheduledExecutor();
    private EventLoopGroup group;
    private long sent;
    private boolean finishedLogged;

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
                boolean ok = terminal.send(TagFrame.encodeJudgement(
                        new TagFrame.Judgement(props.terminalId(), v.vin(), result, defectCode, now)));
                log.info("[{}] 검사 판정 {} {}{}{}", props.terminalId(), v.vin(), result,
                        defectCode == null ? "" : " " + defectCode, ok ? "" : " (미송신: 단말 미연결)");
            }
        });
        if (fleet.finished() && !finishedLogged) {
            finishedLogged = true;
            log.info("모든 차량 라인 통과 완료 (송신 {}건). PLC 시뮬레이터는 계속 동작합니다.", sent);
        }
    }

    /** 태그 센서 상태(TS): 라인 위 차량 태그의 배터리(서서히 감소)와 온도(가끔 과열)를 구역 리더로 송신. */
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
        long ng = fleet.vehicles().stream().mapToLong(v -> v.ngCount).sum();
        log.info("송신 {}건, ACK {}, NAK {}, 검사 NG {}건", sent, acks, naks, ng);
    }

    @PreDestroy
    public void stop() {
        scheduler.shutdownNow();
        readers.values().forEach(ReaderClient::stop);
        if (terminal != null) {
            terminal.stop();
        }
        if (group != null) {
            group.shutdownGracefully(0, 1, TimeUnit.SECONDS);
        }
    }
}
