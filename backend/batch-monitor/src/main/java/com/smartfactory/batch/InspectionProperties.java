package com.smartfactory.batch;

import java.time.Duration;
import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param dailyCron          일일 점검 cron (Quartz)
 * @param tagSilenceMinutes  이 시간 이상 미수신이면 이상 태그
 * @param lowBattery         배터리 경고 기준(%)
 * @param ifFailWindow       IF 실패 조회 구간
 */
@ConfigurationProperties("app.inspection")
public record InspectionProperties(String dailyCron, int tagSilenceMinutes, int lowBattery, Duration ifFailWindow) {
}
