package com.smartfactory.simulator;

import com.ghgande.j2mod.modbus.procimg.SimpleProcessImage;
import com.ghgande.j2mod.modbus.procimg.SimpleRegister;
import com.ghgande.j2mod.modbus.slave.ModbusSlave;
import com.ghgande.j2mod.modbus.slave.ModbusSlaveFactory;
import jakarta.annotation.PreDestroy;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.ThreadLocalRandom;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.context.event.ApplicationReadyEvent;
import org.springframework.context.event.EventListener;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/**
 * PLC 시뮬레이터 (Modbus TCP 슬레이브). unit-id 1~4 = 공정별 설비.
 * 40001 상태(0=정지, 1=가동, 2=알람), 40002~40003 생산 카운터(32bit),
 * 40010 검사 NG 경광등(0=OFF, 1=ON, MES → plc-connector 가 쓰기).
 */
@Component
public class PlcSimulator {

    private static final Logger log = LoggerFactory.getLogger(PlcSimulator.class);
    private static final int UNITS = 4;
    static final int REGISTERS = 10;
    static final int LAMP_INDEX = 9;

    private final SimulatorProperties props;
    private final List<SimpleProcessImage> images = new ArrayList<>();
    private final long[] counters = new long[UNITS];
    private final int[] lamps = new int[UNITS];
    private ModbusSlave slave;

    public PlcSimulator(SimulatorProperties props) {
        this.props = props;
    }

    @EventListener(ApplicationReadyEvent.class)
    public void start() throws Exception {
        slave = ModbusSlaveFactory.createTCPSlave(props.modbusSlavePort(), 5);
        for (int unit = 1; unit <= UNITS; unit++) {
            SimpleProcessImage img = new SimpleProcessImage(unit);
            img.addRegister(new SimpleRegister(1));
            for (int r = 1; r < REGISTERS; r++) {
                img.addRegister(new SimpleRegister(0));
            }
            slave.addProcessImage(unit, img);
            images.add(img);
        }
        slave.open();
        log.info("PLC 시뮬레이터 시작: Modbus TCP port={}, unit 1~{}", props.modbusSlavePort(), UNITS);
    }

    /** 가동 중인 설비는 카운터 증가, 가끔 상태 변경(알람 → 일정 시간 후 복구). */
    @Scheduled(fixedRate = 1000, initialDelay = 2000)
    public void tick() {
        ThreadLocalRandom rnd = ThreadLocalRandom.current();
        for (int i = 0; i < images.size(); i++) {
            SimpleProcessImage img = images.get(i);
            int lamp = img.getRegister(LAMP_INDEX).getValue();
            if (lamp != lamps[i]) {
                log.info("PLC unit {} 경광등(40010) {} -> {}", i + 1, lamps[i] == 0 ? "OFF" : "ON", lamp == 0 ? "OFF" : "ON");
                lamps[i] = lamp;
            }
            int state = img.getRegister(0).getValue();
            if (state == 1) {
                counters[i]++;
                img.getRegister(1).setValue((int) (counters[i] >>> 16) & 0xFFFF);
                img.getRegister(2).setValue((int) counters[i] & 0xFFFF);
            }
            if (rnd.nextDouble() < 0.02) {
                int next = state == 1 ? (rnd.nextDouble() < props.alarmProbability() ? 2 : 0) : 1;
                img.getRegister(0).setValue(next);
                log.info("PLC unit {} 상태 변경 {} -> {}", i + 1, state, next);
            }
        }
    }

    /** 수동 상태 지정 (테스트/시연용) */
    public void setState(int unit, int state) {
        images.get(unit - 1).getRegister(0).setValue(state);
    }

    @PreDestroy
    public void stop() {
        if (slave != null) {
            ModbusSlaveFactory.close();
        }
    }
}
