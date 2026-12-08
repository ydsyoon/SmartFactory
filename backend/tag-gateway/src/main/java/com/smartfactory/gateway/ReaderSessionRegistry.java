package com.smartfactory.gateway;

import java.net.SocketAddress;
import java.time.Instant;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import org.springframework.stereotype.Component;

/** 접속 중인 리더 세션 현황 (모니터링/헬스체크용). */
@Component
public class ReaderSessionRegistry {

    public record Session(String readerId, String remoteAddress, Instant connectedAt, Instant lastSeenAt) {
    }

    private final Map<String, Session> sessions = new ConcurrentHashMap<>();

    public void touch(String channelId, String readerId, SocketAddress remote) {
        Instant now = Instant.now();
        sessions.compute(channelId, (k, old) -> new Session(readerId, String.valueOf(remote),
                old == null ? now : old.connectedAt(), now));
    }

    public void remove(String channelId) {
        sessions.remove(channelId);
    }

    public List<Session> list() {
        return List.copyOf(sessions.values());
    }
}
