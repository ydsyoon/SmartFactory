package com.smartfactory.common.security;

import java.util.Locale;
import java.util.Set;

/**
 * 비밀번호·토큰 등 자격 증명 설정값 검증. 미설정·짧은 값·플레이스홀더·과거 Git 에 공개된 기본값이면 기동을 중단한다(fail-fast).
 */
public final class Secrets {

    /** 과거 버전 설정 파일에 기본값으로 커밋되어 공개된 값 (Git 히스토리에 남아 있으므로 사용 금지) */
    private static final Set<String> PUBLISHED_DEFAULTS = Set.of(
            "admin1234!", "operator1234!",
            "local-dev-only-jwt-secret-change-me-32bytes!",
            "local-dev-alert-webhook-token",
            "local-dev-eai-inbound-key");

    private Secrets() {
    }

    /**
     * @param property  오류 메시지에 표시할 설정 이름 (예: {@code app.security.admin-password(APP_ADMIN_PASSWORD)})
     * @param minLength 최소 길이
     * @return 검증된 값
     * @throws IllegalStateException 값이 안전하지 않은 경우
     */
    public static String require(String property, String value, int minLength) {
        if (value == null || value.isBlank()) {
            throw new IllegalStateException(property + " 이(가) 설정되지 않았습니다. "
                    + "infra\\.env 에 값을 지정하세요 (scripts\\init-env.ps1 로 강한 임의 값 생성 가능).");
        }
        if (value.length() < minLength) {
            throw new IllegalStateException(property + " 은(는) " + minLength + "자 이상이어야 합니다.");
        }
        String lower = value.toLowerCase(Locale.ROOT);
        if (lower.contains("change_me") || lower.contains("changeme") || PUBLISHED_DEFAULTS.contains(value)) {
            throw new IllegalStateException(property + " 에 플레이스홀더 또는 공개된 기본값을 사용할 수 없습니다. 새 임의 값으로 교체하세요.");
        }
        return value;
    }
}
