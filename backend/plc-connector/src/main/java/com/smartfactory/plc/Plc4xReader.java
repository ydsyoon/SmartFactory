package com.smartfactory.plc;

import java.util.concurrent.TimeUnit;
import org.apache.plc4x.java.DefaultPlcDriverManager;
import org.apache.plc4x.java.api.PlcConnection;
import org.apache.plc4x.java.api.PlcDriverManager;
import org.apache.plc4x.java.api.messages.PlcReadResponse;
import org.apache.plc4x.java.api.types.PlcResponseCode;
import org.springframework.stereotype.Component;

/** PLC4X Modbus TCP 로 설비 레지스터를 읽는다. 연결은 설비별로 유지하고 오류 시 재연결한다. */
@Component
public class Plc4xReader implements PlcReader {

    private final PlcDriverManager driverManager = new DefaultPlcDriverManager();
    private final PlcProperties props;
    private final java.util.Map<String, PlcConnection> connections = new java.util.concurrent.ConcurrentHashMap<>();

    public Plc4xReader(PlcProperties props) {
        this.props = props;
    }

    @Override
    public PlcSnapshot read(PlcProperties.Equipment eq) throws Exception {
        PlcConnection conn = connections.get(eq.equipId());
        if (conn == null || !conn.isConnected()) {
            close(eq.equipId());
            conn = driverManager.getConnectionManager().getConnection(eq.connectionString());
            connections.put(eq.equipId(), conn);
        }
        try {
            PlcReadResponse res = conn.readRequestBuilder()
                    .addTagAddress("regs", PlcSnapshot.ADDRESS)
                    .build()
                    .execute()
                    .get(props.timeoutMs(), TimeUnit.MILLISECONDS);
            if (res.getResponseCode("regs") != PlcResponseCode.OK) {
                throw new IllegalStateException("PLC 응답 오류: " + res.getResponseCode("regs"));
            }
            return PlcSnapshot.of(res.getInteger("regs", 0), res.getInteger("regs", 1), res.getInteger("regs", 2));
        } catch (Exception e) {
            close(eq.equipId());
            throw e;
        }
    }

    private void close(String equipId) {
        PlcConnection old = connections.remove(equipId);
        if (old != null) {
            try {
                old.close();
            } catch (Exception ignored) {
                // 이미 끊긴 연결
            }
        }
    }

    @jakarta.annotation.PreDestroy
    public void shutdown() {
        connections.keySet().forEach(this::close);
    }
}
