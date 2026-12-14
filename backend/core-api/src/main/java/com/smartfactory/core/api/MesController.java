package com.smartfactory.core.api;

import com.smartfactory.core.ops.AuditLogMapper;
import com.smartfactory.core.service.InspectionJudgeService;
import com.smartfactory.core.service.PlcCommandPublisher;
import com.smartfactory.mes.Defect;
import com.smartfactory.mes.Equipment;
import com.smartfactory.mes.Inventory;
import com.smartfactory.mes.MesKpiService;
import com.smartfactory.mes.MesService;
import com.smartfactory.mes.ProcessResult;
import com.smartfactory.mes.WorkOrder;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import java.security.Principal;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.List;
import org.springframework.format.annotation.DateTimeFormat;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PatchMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** MES-Lite: 작업지시, 공정실적, 검사 판정/결함, 재고/출고, 설비 상태, KPI */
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

    public record JudgeRequest(@NotBlank @Size(min = 17, max = 17) String vin,
                               @NotBlank @Pattern(regexp = "OK|NG") String result,
                               @Size(max = 6) String defectCode) {
    }

    public record DefectView(Long defectId, String woNo, String vin, String processCode, String defectCode,
                             String terminalId, String status, Instant detectedAt, Instant repairedAt) {
        static DefectView of(Defect d) {
            return new DefectView(d.getDefectId(), d.getWoNo(), d.getVin(), d.getProcessCode(), d.getDefectCode(),
                    d.getTerminalId(), d.getStatus().name(), d.getDetectedAt(), d.getRepairedAt());
        }
    }

    public record InventoryView(String locationCode, String vin, int qty, Instant updatedAt) {
        static InventoryView of(Inventory i) {
            return new InventoryView(i.getId().getLocationCode(), i.getId().getVin(), i.getQty(), i.getUpdatedAt());
        }
    }

    private final MesService mesService;
    private final MesKpiService kpiService;
    private final InspectionJudgeService judgeService;
    private final PlcCommandPublisher plcCommands;
    private final AuditLogMapper audit;

    public MesController(MesService mesService, MesKpiService kpiService, InspectionJudgeService judgeService,
                         PlcCommandPublisher plcCommands, AuditLogMapper audit) {
        this.mesService = mesService;
        this.kpiService = kpiService;
        this.judgeService = judgeService;
        this.plcCommands = plcCommands;
        this.audit = audit;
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

    /** 검사 판정 (작업자 단말 장애 시 REST 대체 입력). 단말 ID 대신 사용자명이 기록된다. */
    @PostMapping("/api/process-results/judge")
    public MesService.JudgeOutcome judge(@Valid @RequestBody JudgeRequest req, Principal user, HttpServletRequest http) {
        String operator = user.getName().length() > 10 ? user.getName().substring(0, 10) : user.getName();
        MesService.JudgeOutcome outcome = judgeService.judge(req.vin(), req.result(), req.defectCode(), operator,
                Instant.now());
        audit.insert(user.getName(), "INSPECTION_JUDGE", req.vin() + ":" + req.result(), http.getRemoteAddr());
        return outcome;
    }

    /** 결함 조회 (검출일 기준, 기본: 오늘) */
    @GetMapping("/api/defects")
    public List<DefectView> defects(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate date,
            @RequestParam(required = false) Defect.Status status) {
        LocalDate d = date == null ? LocalDate.now(KST) : date;
        return mesService.defects(start(d), start(d.plusDays(1)), status).stream().map(DefectView::of).toList();
    }

    /** 수리 공정을 거치지 않은 결함의 수동 수리 완료 처리 */
    @PatchMapping("/api/defects/{defectId}/repair")
    public DefectView repair(@PathVariable long defectId, Principal user, HttpServletRequest http) {
        DefectView view = DefectView.of(mesService.repairDefect(defectId, Instant.now()));
        audit.insert(user.getName(), "DEFECT_REPAIR", String.valueOf(defectId), http.getRemoteAddr());
        plcCommands.syncInspectionLamp("manual repair " + defectId);
        return view;
    }

    /** 재고 조회 (기본: 출고 대기 YARD) */
    @GetMapping("/api/inventories")
    public List<InventoryView> inventories(@RequestParam(defaultValue = MesService.YARD) String location) {
        return mesService.inventories(location).stream().map(InventoryView::of).toList();
    }

    /** 출고: YARD 재고 차감 + 작업지시 SHIPPED */
    @PostMapping("/api/inventories/{vin}/ship")
    public WorkOrderView ship(@PathVariable String vin, Principal user, HttpServletRequest http) {
        WorkOrderView view = WorkOrderView.of(mesService.ship(vin));
        audit.insert(user.getName(), "INVENTORY_SHIP", vin, http.getRemoteAddr());
        return view;
    }

    /** KPI: 공정별 체류시간 (Out 일자 기준) */
    @GetMapping("/api/kpi/dwell")
    public List<MesKpiService.DwellStat> dwell(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate date) {
        LocalDate d = date == null ? LocalDate.now(KST) : date;
        return kpiService.dwell(start(d), start(d.plusDays(1)));
    }

    /** KPI: 검사 품질 (NG율, 직행률, 결함/수리) */
    @GetMapping("/api/kpi/quality")
    public MesKpiService.QualityKpi quality(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate date) {
        LocalDate d = date == null ? LocalDate.now(KST) : date;
        return kpiService.quality(start(d), start(d.plusDays(1)));
    }

    private static Instant start(LocalDate d) {
        return d.atStartOfDay(KST).toInstant();
    }

    @GetMapping("/api/equipments/status")
    public List<EquipmentView> equipments() {
        return mesService.equipments().stream().map(EquipmentView::of).toList();
    }
}
