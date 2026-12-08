package com.smartfactory.core.api;

import com.smartfactory.mes.Equipment;
import com.smartfactory.mes.MesService;
import com.smartfactory.mes.ProcessResult;
import com.smartfactory.mes.WorkOrder;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.List;
import org.springframework.format.annotation.DateTimeFormat;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** MES-Lite: 작업지시, 공정실적, 설비 상태 */
@RestController
public class MesController {

    private static final ZoneId KST = ZoneId.of("Asia/Seoul");

    public record WorkOrderRequest(@NotBlank @Size(max = 20) String woNo, @NotBlank @Size(min = 17, max = 17) String vin,
                                   @NotBlank @Size(max = 30) String model, @NotNull LocalDate planDate) {
    }

    public record WorkOrderView(String woNo, String vin, String model, LocalDate planDate, String status) {
        static WorkOrderView of(WorkOrder w) {
            return new WorkOrderView(w.getWoNo(), w.getVin(), w.getModel(), w.getPlanDate(), w.getStatus().name());
        }
    }

    public record ProcessResultView(Long id, String woNo, String vin, String processCode, Instant inTime,
                                    Instant outTime, String result) {
        static ProcessResultView of(ProcessResult r) {
            return new ProcessResultView(r.getId(), r.getWoNo(), r.getVin(), r.getProcessCode(), r.getInTime(),
                    r.getOutTime(), r.getResult());
        }
    }

    public record EquipmentView(String equipId, String processCode, String plcIp, String status) {
        static EquipmentView of(Equipment e) {
            return new EquipmentView(e.getEquipId(), e.getProcessCode(), e.getPlcIp(), e.getStatus());
        }
    }

    private final MesService mesService;

    public MesController(MesService mesService) {
        this.mesService = mesService;
    }

    @GetMapping("/api/work-orders")
    public List<WorkOrderView> workOrders(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate planDate) {
        return mesService.workOrders(planDate).stream().map(WorkOrderView::of).toList();
    }

    @PostMapping("/api/work-orders")
    @ResponseStatus(HttpStatus.CREATED)
    public WorkOrderView createWorkOrder(@Valid @RequestBody WorkOrderRequest req) {
        return WorkOrderView.of(mesService.createWorkOrder(req.woNo(), req.vin(), req.model(), req.planDate()));
    }

    /** 공정실적 조회 (투입일 기준, 기본: 오늘) */
    @GetMapping("/api/process-results")
    public List<ProcessResultView> processResults(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate date) {
        LocalDate d = date == null ? LocalDate.now(KST) : date;
        return mesService.processResults(d.atStartOfDay(KST).toInstant(), d.plusDays(1).atStartOfDay(KST).toInstant())
                .stream().map(ProcessResultView::of).toList();
    }

    @GetMapping("/api/equipments/status")
    public List<EquipmentView> equipments() {
        return mesService.equipments().stream().map(EquipmentView::of).toList();
    }
}
