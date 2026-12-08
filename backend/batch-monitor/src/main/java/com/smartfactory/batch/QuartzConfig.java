package com.smartfactory.batch;

import org.quartz.CronScheduleBuilder;
import org.quartz.DisallowConcurrentExecution;
import org.quartz.JobBuilder;
import org.quartz.JobDetail;
import org.quartz.JobExecutionContext;
import org.quartz.JobExecutionException;
import org.quartz.Trigger;
import org.quartz.TriggerBuilder;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.scheduling.quartz.QuartzJobBean;

/** Quartz 로 매일 06:00(KST) 일일 점검 Job 실행 */
@Configuration
public class QuartzConfig {

    @DisallowConcurrentExecution
    public static class DailyInspectionQuartzJob extends QuartzJobBean {

        private static final Logger log = LoggerFactory.getLogger(DailyInspectionQuartzJob.class);

        private InspectionRunner runner;

        @org.springframework.beans.factory.annotation.Autowired
        public void setRunner(InspectionRunner runner) {
            this.runner = runner;
        }

        @Override
        protected void executeInternal(JobExecutionContext context) throws JobExecutionException {
            try {
                log.info("일일 점검 시작 (Quartz)");
                log.info("일일 점검 종료: {}", runner.run().getStatus());
            } catch (Exception e) {
                throw new JobExecutionException(e);
            }
        }
    }

    @Bean
    public JobDetail dailyInspectionJobDetail() {
        return JobBuilder.newJob(DailyInspectionQuartzJob.class).withIdentity("dailyInspection").storeDurably().build();
    }

    @Bean
    public Trigger dailyInspectionTrigger(JobDetail dailyInspectionJobDetail, InspectionProperties props) {
        return TriggerBuilder.newTrigger()
                .forJob(dailyInspectionJobDetail)
                .withIdentity("dailyInspectionTrigger")
                .withSchedule(CronScheduleBuilder.cronSchedule(props.dailyCron())
                        .inTimeZone(java.util.TimeZone.getTimeZone("Asia/Seoul")))
                .build();
    }
}
