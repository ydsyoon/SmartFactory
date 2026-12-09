package com.smartfactory.batch;

import java.time.Duration;
import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param dailyCron          일일 점검 cron (Quartz)
 * @param tagSilenceMinutes  이 시간 이상 미수신이면 이상 태그
 * @param lowBattery         배터리 경고 기준(%)
 * @param ifFailWindow       IF 실패 조회 구간
 * @param weekly             주간 점검 설정
 */
@ConfigurationProperties("app.inspection")
public record InspectionProperties(String dailyCron, int tagSilenceMinutes, int lowBattery, Duration ifFailWindow,
                                   Weekly weekly) {

    /**
     * @param cron              주간 점검 cron (Quartz)
     * @param readDropRate      직전 주 대비 태그 인식량 감소율 경고 기준 (0~1)
     * @param batteryPlan       교체 계획 대상 배터리 기준(%)
     * @param ifFailRate        시스템별 IF 실패율 경고 기준 (0~1)
     * @param unackedAlarmDays  이 기간 이상 미확인 알람이면 경고
     * @param storageWarnGb     tag_db 용량 경고 기준(GB)
     */
    public record Weekly(String cron, double readDropRate, int batteryPlan, double ifFailRate, int unackedAlarmDays,
                         double storageWarnGb) {
    }
}
