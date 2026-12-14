package com.smartfactory.plc;

import java.util.concurrent.TimeUnit;
import org.apache.plc4x.java.DefaultPlcDriverManager;
import org.apache.plc4x.java.api.PlcConnection;
import org.apache.plc4x.java.api.PlcDriverManager;
import org.apache.plc4x.java.api.messages.PlcReadResponse;
import org.apache.plc4x.java.api.messages.PlcWriteResponse;
import org.apache.plc4x.java.api.types.PlcResponseCode;
import org.springframework.stereotype.Component;

/** PLC4X Modbus TCP 로 설비 레지스터를 읽고/쓴다. 연결은 설비별로 유지하고 오류 시 재연결한다. */
@Component
public class Plc4xReader implements PlcReader, PlcWriter {

    private final PlcDriverManager driverManager = new DefaultPlcDriverManager();
    private final PlcProperties props;
    private final java.util.Map<String, PlcConnection> connections = new java.util.concurrent.ConcurrentHashMap<>();

    public Plc4xReader(PlcProperties props) {
        this.props = props;
    }

    @Override
    public PlcSnapshot read(PlcProperties.Equipment eq) throws Exception {
        PlcConnection conn = connection(eq);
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

    @Override
    public void writeRegister(PlcProperties.Equipment eq, int register, int value) throws Exception {
        if (register < 40001 || register > 49999) {
            throw new IllegalArgumentException("홀딩 레지스터 범위(40001~49999) 아님: " + register);
        }
        if (value < 0 || value > Short.MAX_VALUE) {
            throw new IllegalArgumentException("레지스터 값 범위(0~32767) 아님: " + value);
        }
        PlcConnection conn = connection(eq);
        try {
            PlcWriteResponse res = conn.writeRequestBuilder()
                    .addTagAddress("reg", "holding-register:" + (register - 40000), value)
                    .build()
                    .execute()
                    .get(props.timeoutMs(), TimeUnit.MILLISECONDS);
            if (res.getResponseCode("reg") != PlcResponseCode.OK) {
                throw new IllegalStateException("PLC 쓰기 응답 오류: " + res.getResponseCode("reg"));
            }
        } catch (Exception e) {
            close(eq.equipId());
            throw e;
        }
    }

    /** 폴링 스레드와 MQ 명령 스레드가 함께 쓰므로 연결 획득은 직렬화한다. */
    private synchronized PlcConnection connection(PlcProperties.Equipment eq) throws Exception {
        PlcConnection conn = connections.get(eq.equipId());
        if (conn == null || !conn.isConnected()) {
            close(eq.equipId());
            conn = driverManager.getConnectionManager().getConnection(eq.connectionString());
            connections.put(eq.equipId(), conn);
        }
        return conn;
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
