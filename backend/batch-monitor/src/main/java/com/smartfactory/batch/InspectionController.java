package com.smartfactory.batch;

import java.util.Map;
import org.springframework.batch.core.job.JobExecution;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** 운영자 수동 점검 실행 (내부망 전용 포트) */
@RestController
public class InspectionController {

    private final InspectionRunner runner;

    public InspectionController(InspectionRunner runner) {
        this.runner = runner;
    }

    /** @param type DAILY(기본) / WEEKLY */
    @PostMapping("/api/inspections/run")
    @ResponseStatus(HttpStatus.OK)
    public Map<String, Object> run(@RequestParam(defaultValue = "DAILY") InspectionPeriod type) throws Exception {
        JobExecution execution = runner.run(type);
        return Map.of("executionId", execution.getId(), "type", type.name(), "status", execution.getStatus().toString());
    }
}
