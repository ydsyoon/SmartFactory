package com.smartfactory.common.security;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import org.junit.jupiter.api.Test;

class SecretsTest {

    @Test
    void rejectsMissingShortPlaceholderAndPublishedDefaults() {
        assertThatThrownBy(() -> Secrets.require("X", null, 12)).hasMessageContaining("설정되지 않았습니다");
        assertThatThrownBy(() -> Secrets.require("X", "  ", 12)).hasMessageContaining("설정되지 않았습니다");
        assertThatThrownBy(() -> Secrets.require("X", "short", 12)).hasMessageContaining("12자 이상");
        assertThatThrownBy(() -> Secrets.require("X", "change_me_admin", 12)).hasMessageContaining("플레이스홀더");
        assertThatThrownBy(() -> Secrets.require("X", "operator1234!", 12)).hasMessageContaining("공개된 기본값");
    }

    @Test
    void acceptsStrongValue() {
        assertThat(Secrets.require("X", "q8V-3nTz_7wLp2Rk", 12)).isEqualTo("q8V-3nTz_7wLp2Rk");
    }
}
