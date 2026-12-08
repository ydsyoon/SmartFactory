package com.smartfactory.simulator;

import com.smartfactory.common.protocol.TagFrame;
import io.netty.channel.EventLoopGroup;
import jakarta.annotation.PreDestroy;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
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
 * x>400 이면 공정 구역 밖 → core-api 가 최종 공정(INSP) Out 및 작업지시 완료 처리.
 */
@Component
public class TagSimulation implements ApplicationRunner {

    private static final Logger log = LoggerFactory.getLogger(TagSimulation.class);

    private final SimulatorProperties props;
    private final VehicleFleet fleet;
    private final CoreApiBootstrap bootstrap;
    private final List<ReaderClient> readers = new ArrayList<>();
    private final ScheduledExecutorService scheduler = Executors.newSingleThreadScheduledExecutor();
    private EventLoopGroup group;
    private long sent;
    private boolean finishedLogged;

    public TagSimulation(SimulatorProperties props, VehicleFleet fleet, CoreApiBootstrap bootstrap) {
        this.props = props;
        this.fleet = fleet;
        this.bootstrap = bootstrap;
    }

    @Override
    public void run(ApplicationArguments args) {
        if (props.bootstrap().enabled()) {
            bootstrap.run();
        }
        group = ReaderClient.newGroup();
        for (int i = 1; i <= props.readerCount(); i++) {
            ReaderClient reader = new ReaderClient(String.format("RD-%02d", i), props.gatewayHost(), props.gatewayPort(), group);
            readers.add(reader);
            reader.connect();
        }
        scheduler.scheduleAtFixedRate(this::safeTick, 2000, props.readIntervalMs(), TimeUnit.MILLISECONDS);
        scheduler.scheduleAtFixedRate(this::heartbeat, props.heartbeatSeconds(), props.heartbeatSeconds(), TimeUnit.SECONDS);
        scheduler.scheduleAtFixedRate(this::report, 10, 10, TimeUnit.SECONDS);
    }

    private void safeTick() {
        try {
            tick();
        } catch (RuntimeException e) {
            log.error("시뮬레이션 tick 오류", e);
        }
    }

    void tick() {
        double step = props.speed() * props.readIntervalMs() / 1000.0;
        ThreadLocalRandom rnd = ThreadLocalRandom.current();
        Instant now = Instant.now();
        for (VehicleFleet.Vehicle v : fleet.vehicles()) {
            if (v.x > VehicleFleet.LINE_END) {
                continue;
            }
            v.x += step;
            if (!v.onLine()) {
                continue;
            }
            int readerIndex = Math.min((int) (v.x / 100), readers.size() - 1);
            ReaderClient reader = readers.get(readerIndex);
            TagFrame.TagRead read = new TagFrame.TagRead(reader.readerId, v.tagId(), -40 - rnd.nextInt(40),
                    BigDecimal.valueOf(Math.min(v.x, 9999)).setScale(2, RoundingMode.HALF_UP),
                    BigDecimal.valueOf(v.y() + rnd.nextDouble(-0.5, 0.5)).setScale(2, RoundingMode.HALF_UP),
                    now);
            if (reader.send(TagFrame.encodeTagRead(read))) {
                sent++;
            }
        }
        if (fleet.finished() && !finishedLogged) {
            finishedLogged = true;
            log.info("모든 차량 라인 통과 완료 (송신 {}건). PLC 시뮬레이터는 계속 동작합니다.", sent);
        }
    }

    private void heartbeat() {
        readers.forEach(r -> r.send(TagFrame.encodeHeartbeat(r.readerId)));
    }

    private void report() {
        long acks = readers.stream().mapToLong(r -> r.acks.get()).sum();
        long naks = readers.stream().mapToLong(r -> r.naks.get()).sum();
        log.info("송신 {}건, ACK {}, NAK {}", sent, acks, naks);
    }

    @PreDestroy
    public void stop() {
        scheduler.shutdownNow();
        readers.forEach(ReaderClient::stop);
        if (group != null) {
            group.shutdownGracefully(0, 1, TimeUnit.SECONDS);
        }
    }
}
