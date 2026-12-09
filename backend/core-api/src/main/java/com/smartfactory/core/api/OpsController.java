package com.smartfactory.core.api;

import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.core.ops.AuditLogMapper;
import com.smartfactory.core.ops.IfMessageLogMapper;
import com.smartfactory.core.ops.InspectionMapper;
import com.smartfactory.core.service.InterfaceService;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.Pattern;
import java.security.Principal;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.List;
import java.util.NoSuchElementException;
import org.springframework.format.annotation.DateTimeFormat;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PatchMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** 운영: EAI 이력/재전송, 점검 결과, 알람 */
@RestController
public class OpsController {

    private final IfMessageLogMapper ifLogs;
    private final InterfaceService interfaceService;
    private final InspectionMapper inspections;
    private final AlarmMapper alarms;
    private final AuditLogMapper audit;

    public OpsController(IfMessageLogMapper ifLogs, InterfaceService interfaceService, InspectionMapper inspections,
                         AlarmMapper alarms, AuditLogMapper audit) {
        this.ifLogs = ifLogs;
        this.interfaceService = interfaceService;
        this.inspections = inspections;
        this.alarms = alarms;
        this.audit = audit;
    }

    @GetMapping("/api/interfaces/logs")
    public List<IfMessageLogMapper.IfMessageLog> interfaceLogs(
            @RequestParam(required = false) String status,
            @RequestParam(defaultValue = "100") @Min(1) @Max(1000) int limit) {
        return ifLogs.findRecent(status, limit);
    }

    @PostMapping("/api/interfaces/{ifId}/resend")
    @ResponseStatus(HttpStatus.ACCEPTED)
    public void resend(@PathVariable long ifId, Principal user, HttpServletRequest http) {
        interfaceService.resend(ifId);
        audit.insert(user.getName(), "IF_RESEND", String.valueOf(ifId), http.getRemoteAddr());
    }

    /** 점검 결과 조회. period=DAILY/WEEKLY (생략 시 전체) */
    @GetMapping("/api/inspections")
    public List<InspectionMapper.InspectionResult> inspections(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate date,
            @RequestParam(required = false) @Pattern(regexp = "DAILY|WEEKLY") String period) {
        return inspections.findByDate(date == null ? LocalDate.now(ZoneId.of("Asia/Seoul")) : date, period);
    }

    @GetMapping("/api/alarms")
    public List<AlarmMapper.Alarm> alarms(@RequestParam(required = false) String ackYn,
                                          @RequestParam(defaultValue = "100") @Min(1) @Max(1000) int limit) {
        return alarms.findRecent(ackYn, limit);
    }

    @PatchMapping("/api/alarms/{alarmId}/ack")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void ack(@PathVariable long alarmId, Principal user, HttpServletRequest http) {
        if (alarms.acknowledge(alarmId) == 0) {
            throw new NoSuchElementException("미확인 알람 없음: " + alarmId);
        }
        audit.insert(user.getName(), "ALARM_ACK", String.valueOf(alarmId), http.getRemoteAddr());
    }
}
