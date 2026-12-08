package com.smartfactory.plc;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import com.ghgande.j2mod.modbus.procimg.SimpleProcessImage;
import com.ghgande.j2mod.modbus.procimg.SimpleRegister;
import com.ghgande.j2mod.modbus.slave.ModbusSlave;
import com.ghgande.j2mod.modbus.slave.ModbusSlaveFactory;
import java.net.ServerSocket;
import java.util.List;
import org.junit.jupiter.api.AfterAll;
import org.junit.jupiter.api.BeforeAll;
import org.junit.jupiter.api.Test;

/** j2mod Modbus 슬레이브를 띄우고 PLC4X 로 40001~40003 을 읽어 주소 매핑과 unit-id 라우팅을 검증한다. */
class Plc4xReaderTest {

    static ModbusSlave slave;
    static int port;
    static SimpleProcessImage unit2;

    @BeforeAll
    static void startSlave() throws Exception {
        try (ServerSocket s = new ServerSocket(0)) {
            port = s.getLocalPort();
        }
        slave = ModbusSlaveFactory.createTCPSlave(port, 2);
        slave.addProcessImage(1, image(1, 1, 0, 70000 & 0xFFFF));
        unit2 = image(2, 2, 1, 5);
        slave.addProcessImage(2, unit2);
        slave.open();
    }

    @AfterAll
    static void stopSlave() {
        ModbusSlaveFactory.close();
    }

    private static SimpleProcessImage image(int unitId, int state, int high, int low) {
        SimpleProcessImage img = new SimpleProcessImage(unitId);
        img.addRegister(new SimpleRegister(state));
        img.addRegister(new SimpleRegister(high));
        img.addRegister(new SimpleRegister(low));
        return img;
    }

    private Plc4xReader reader(PlcProperties.Equipment... eqs) {
        return new Plc4xReader(new PlcProperties(1000, 3000, List.of(eqs)));
    }

    @Test
    void readsStateAndCounterFromHoldingRegisters() throws Exception {
        var eq1 = new PlcProperties.Equipment("EQ-1", "127.0.0.1", port, 1);
        var eq2 = new PlcProperties.Equipment("EQ-2", "127.0.0.1", port, 2);
        Plc4xReader reader = reader(eq1, eq2);
        try {
            assertThat(reader.read(eq1)).isEqualTo(new PlcSnapshot(1, 70000 & 0xFFFF));
            assertThat(reader.read(eq2)).isEqualTo(new PlcSnapshot(2, 65536 + 5));

            unit2.getRegister(0).setValue(0);
            assertThat(reader.read(eq2).state()).isZero();
        } finally {
            reader.shutdown();
        }
    }

    @Test
    void failsWhenPlcUnreachable() {
        var eq = new PlcProperties.Equipment("EQ-X", "127.0.0.1", 1, 1);
        Plc4xReader reader = reader(eq);
        assertThatThrownBy(() -> reader.read(eq)).isInstanceOf(Exception.class);
        reader.shutdown();
    }
}
