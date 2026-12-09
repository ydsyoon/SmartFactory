package com.smartfactory.batch;

import java.time.Instant;
import java.time.LocalDate;
import java.util.function.Function;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.builder.JobBuilder;
import org.springframework.batch.core.repository.JobRepository;
import org.springframework.batch.core.step.Step;
import org.springframework.batch.core.step.builder.StepBuilder;
import org.springframework.batch.infrastructure.repeat.RepeatStatus;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.transaction.PlatformTransactionManager;

/** 일일 점검 Job: 미수신 태그 → 배터리 → IF 실패 → 파티션 생성. 항목 실패가 다음 항목을 막지 않는다. */
@Configuration
public class DailyInspectionJobConfig {

    public static final String JOB_NAME = "dailyInspectionJob";
    public static final String PARAM_CHECK_DATE = "checkDate";
    public static final String PARAM_RUN_AT = "runAt";

    @Bean
    public Job dailyInspectionJob(JobRepository jobRepository, PlatformTransactionManager tx, InspectionService service) {
        InspectionPeriod p = InspectionPeriod.DAILY;
        return new JobBuilder(JOB_NAME, jobRepository)
                .start(step("silentTagStep", p, jobRepository, tx, service, (ctx) -> service.silentTags(ctx.runAt())))
                .next(step("lowBatteryStep", p, jobRepository, tx, service, (ctx) -> service.lowBatteryTags()))
                .next(step("interfaceFailStep", p, jobRepository, tx, service, (ctx) -> service.interfaceFailures(ctx.runAt())))
                .next(step("partitionStep", p, jobRepository, tx, service, (ctx) -> service.ensureNextPartition(ctx.checkDate())))
                .build();
    }

    record Ctx(LocalDate checkDate, Instant runAt) {
    }

    static Step step(String name, InspectionPeriod period, JobRepository repo, PlatformTransactionManager tx,
                     InspectionService service, Function<Ctx, InspectionService.Result> check) {
        return new StepBuilder(name, repo)
                .tasklet((contribution, chunk) -> {
                    var params = chunk.getStepContext().getStepExecution().getJobParameters();
                    Ctx ctx = new Ctx(LocalDate.parse(params.getString(PARAM_CHECK_DATE)),
                            Instant.ofEpochMilli(params.getLong(PARAM_RUN_AT)));
                    service.save(ctx.checkDate(), period, check.apply(ctx));
                    return RepeatStatus.FINISHED;
                }, tx)
                .build();
    }
}
