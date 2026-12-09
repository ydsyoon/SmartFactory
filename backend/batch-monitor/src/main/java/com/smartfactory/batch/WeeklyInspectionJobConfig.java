package com.smartfactory.batch;

import static com.smartfactory.batch.DailyInspectionJobConfig.step;

import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.builder.JobBuilder;
import org.springframework.batch.core.repository.JobRepository;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.transaction.PlatformTransactionManager;

/**
 * 주간 점검 Job: 인식량 추이 → 배터리 교체 계획 → IF 실패율 → 장기 미확인 알람 → 저장소 용량.
 * 일일 점검이 "지금 이상"을 찾는다면, 주간 점검은 추세·계획(예방 정비) 관점의 항목을 본다.
 */
@Configuration
public class WeeklyInspectionJobConfig {

    public static final String JOB_NAME = "weeklyInspectionJob";

    @Bean
    public Job weeklyInspectionJob(JobRepository jobRepository, PlatformTransactionManager tx, InspectionService service) {
        InspectionPeriod p = InspectionPeriod.WEEKLY;
        return new JobBuilder(JOB_NAME, jobRepository)
                .start(step("readTrendStep", p, jobRepository, tx, service, (ctx) -> service.readTrend(ctx.runAt())))
                .next(step("batteryPlanStep", p, jobRepository, tx, service, (ctx) -> service.batteryReplacementPlan()))
                .next(step("interfaceFailRateStep", p, jobRepository, tx, service, (ctx) -> service.interfaceFailRate(ctx.runAt())))
                .next(step("unackedAlarmStep", p, jobRepository, tx, service, (ctx) -> service.staleUnackedAlarms(ctx.runAt())))
                .next(step("storageStep", p, jobRepository, tx, service, (ctx) -> service.storageUsage()))
                .build();
    }
}
