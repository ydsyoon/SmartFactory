package com.smartfactory.batch;

import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneId;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.JobExecution;
import org.springframework.batch.core.job.parameters.JobParameters;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.batch.core.launch.JobOperator;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.stereotype.Component;

@Component
public class InspectionRunner {

    private final JobOperator jobOperator;
    private final Job dailyInspectionJob;
    private final Job weeklyInspectionJob;

    public InspectionRunner(JobOperator jobOperator,
                            @Qualifier("dailyInspectionJob") Job dailyInspectionJob,
                            @Qualifier("weeklyInspectionJob") Job weeklyInspectionJob) {
        this.jobOperator = jobOperator;
        this.dailyInspectionJob = dailyInspectionJob;
        this.weeklyInspectionJob = weeklyInspectionJob;
    }

    public JobExecution run() throws Exception {
        return run(InspectionPeriod.DAILY);
    }

    /** 실행 시각을 파라미터에 넣어 같은 날 수동 재실행도 허용한다. */
    public JobExecution run(InspectionPeriod period) throws Exception {
        Instant now = Instant.now();
        JobParameters params = new JobParametersBuilder()
                .addString(DailyInspectionJobConfig.PARAM_CHECK_DATE, LocalDate.now(ZoneId.of("Asia/Seoul")).toString())
                .addLong(DailyInspectionJobConfig.PARAM_RUN_AT, now.toEpochMilli())
                .toJobParameters();
        return jobOperator.start(period == InspectionPeriod.WEEKLY ? weeklyInspectionJob : dailyInspectionJob, params);
    }
}
