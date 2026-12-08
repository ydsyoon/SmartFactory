package com.smartfactory.gateway;

import com.github.benmanes.caffeine.cache.Cache;
import com.github.benmanes.caffeine.cache.Caffeine;
import java.time.Duration;
import org.springframework.stereotype.Component;

/** 동일 리더·태그가 설정 시간 안에 다시 인식되면 중복으로 판단한다. */
@Component
public class DuplicateFilter {

    private final Cache<String, Boolean> recent;

    public DuplicateFilter(GatewayProperties props) {
        this.recent = Caffeine.newBuilder()
                .expireAfterWrite(Duration.ofSeconds(props.duplicateWindowSeconds()))
                .maximumSize(100_000)
                .build();
    }

    public boolean isDuplicate(String readerId, String tagId) {
        return recent.getIfPresent(key(readerId, tagId)) != null;
    }

    /** MQ 발행 성공 후 기록한다 (발행 실패 시 리더 재전송을 중복으로 버리지 않기 위함). */
    public void markAccepted(String readerId, String tagId) {
        recent.put(key(readerId, tagId), Boolean.TRUE);
    }

    private static String key(String readerId, String tagId) {
        return readerId + '|' + tagId;
    }
}
