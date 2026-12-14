package com.smartfactory.mes;

import com.smartfactory.common.message.ProcessCompletedEvent;
import java.time.Instant;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.EnumSet;
import java.util.List;
import java.util.NoSuchElementException;
import java.util.Optional;
import java.util.Set;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** MES-Lite 업무 서비스: 작업지시, 공정 In/Out 실적, 검사 판정/결함, 설비 상태, 재고. */
@Service
@Transactional(transactionManager = MesService.TX)
public class MesService {

    public static final String TX = "mesTransactionManager";
    public static final String RESULT_OK = "OK";
    public static final String RESULT_NG = "NG";
    /** 작업자 단말에서 판정하는 검사 공정 */
    public static final String INSPECTION = "INSP";
    /** NG 차량이 우회하는 수리 공정 (통과 시 미결 결함 자동 종결) */
    public static final String REPAIR = "REPAIR";
    /** 최종 공정 완료 차량의 출고 대기 재고 위치 */
    public static final String YARD = "YARD";

    private static final EnumSet<WorkOrder.Status> ACTIVE = EnumSet.of(WorkOrder.Status.PLANNED, WorkOrder.Status.IN_PROGRESS);

    private final WorkOrderRepository workOrders;
    private final ProcessResultRepository results;
    private final ProcessMasterRepository processes;
    private final EquipmentRepository equipments;
    private final EquipmentStatusLogRepository statusLogs;
    private final InventoryRepository inventories;
    private final DefectRepository defects;

    /** 판정 처리 결과. duplicate 면 같은 판정이 이미 반영돼 있어 아무것도 바꾸지 않았다. */
    public record JudgeOutcome(String woNo, Long processResultId, Long defectId, boolean duplicate) {
    }

    public MesService(WorkOrderRepository workOrders, ProcessResultRepository results, ProcessMasterRepository processes,
                      EquipmentRepository equipments, EquipmentStatusLogRepository statusLogs,
                      InventoryRepository inventories, DefectRepository defects) {
        this.workOrders = workOrders;
        this.results = results;
        this.processes = processes;
        this.equipments = equipments;
        this.statusLogs = statusLogs;
        this.inventories = inventories;
        this.defects = defects;
    }

    public WorkOrder createWorkOrder(String woNo, String vin, String model, LocalDate planDate) {
        if (workOrders.existsById(woNo)) {
            throw new IllegalStateException("이미 존재하는 작업지시: " + woNo);
        }
        if (workOrders.existsByVin(vin)) {
            throw new IllegalStateException("이미 작업지시가 있는 VIN: " + vin);
        }
        return workOrders.save(new WorkOrder(woNo, vin, model, planDate));
    }

    /**
     * ERP 인바운드 작업지시 등록(멱등). 같은 작업지시 번호 재수신은 무시한다.
     *
     * @return 새로 등록했으면 true, 이미 있으면 false
     * @throws IllegalStateException 다른 작업지시에 이미 배정된 VIN
     */
    public boolean createWorkOrderIfAbsent(String woNo, String vin, String model, LocalDate planDate) {
        if (workOrders.existsById(woNo)) {
            return false;
        }
        createWorkOrder(woNo, vin, model, planDate);
        return true;
    }

    /** 미결(OPEN) 결함 수. 검사 설비 NG 경광등 동기화에 사용한다. */
    @Transactional(transactionManager = TX, readOnly = true)
    public long openDefectCount() {
        return defects.countByStatus(Defect.Status.OPEN);
    }

    @Transactional(transactionManager = TX, readOnly = true)
    public List<WorkOrder> workOrders(LocalDate planDate) {
        return planDate == null ? workOrders.findAll() : workOrders.findByPlanDateOrderByWoNo(planDate);
    }

    @Transactional(transactionManager = TX, readOnly = true)
    public Optional<WorkOrder> activeWorkOrder(String vin) {
        return workOrders.findFirstByVinAndStatusIn(vin, ACTIVE);
    }

    @Transactional(transactionManager = TX, readOnly = true)
    public List<ProcessResult> processResults(Instant from, Instant to) {
        return results.findByInTimeGreaterThanEqualAndInTimeLessThanOrderByInTime(from, to);
    }

    /**
     * 차량의 공정 구역이 바뀌었을 때 호출한다.
     * 진행 중인 공정을 Out 처리하고(검사 판정이 있으면 그 결과, 없으면 OK), 새 공정이 있으면 In 실적을 만든다.
     * 마지막 공정을 OK 로 벗어나고 미결 결함이 없으면 작업지시를 완료하고 출고 대기 재고(YARD)에 넣는다.
     * NG 로 벗어나면 작업지시는 진행 중으로 남고, 수리(REPAIR) 공정을 벗어날 때 미결 결함을 수리 완료 처리한다.
     *
     * @param newProcessCode 새 공정 코드 (공정 구역 밖이면 null)
     * @return Out 처리된 공정의 완료 이벤트 (ERP 연계 대상)
     */
    public Optional<ProcessCompletedEvent> changeProcess(String vin, String newProcessCode, Instant at) {
        Optional<WorkOrder> found = workOrders.findFirstByVinAndStatusIn(vin, ACTIVE);
        if (found.isEmpty()) {
            return Optional.empty();
        }
        WorkOrder wo = found.get();
        Optional<ProcessResult> open = results.findFirstByWoNoAndOutTimeIsNullOrderByInTimeDesc(wo.getWoNo());
        if (open.isPresent() && open.get().getProcessCode().equals(newProcessCode)) {
            return Optional.empty();
        }

        ProcessCompletedEvent completed = null;
        if (open.isPresent()) {
            ProcessResult pr = open.get();
            String result = pr.getResult() == null ? RESULT_OK : pr.getResult();
            pr.out(at, result);
            completed = new ProcessCompletedEvent(UUID.randomUUID().toString(), wo.getWoNo(), wo.getVin(),
                    wo.getModel(), pr.getProcessCode(), pr.getInTime(), at, result);
            if (REPAIR.equals(pr.getProcessCode())) {
                defects.findByVinAndStatus(wo.getVin(), Defect.Status.OPEN).forEach(d -> d.repair(at));
            }
            if (newProcessCode == null && RESULT_OK.equals(result) && pr.getProcessCode().equals(lastProcessCode())
                    && defects.findByVinAndStatus(wo.getVin(), Defect.Status.OPEN).isEmpty()) {
                wo.complete();
                inventories.save(new Inventory(YARD, wo.getVin(), 1));
            }
        }
        if (newProcessCode != null) {
            results.save(new ProcessResult(wo.getWoNo(), wo.getVin(), newProcessCode, at));
            wo.start();
        }
        return Optional.ofNullable(completed);
    }

    /**
     * 작업자 단말(또는 REST) 검사 판정을 진행 중인 검사(INSP) 실적에 기록한다. NG 면 결함을 등록한다.
     * 같은 판정 재수신은 멱등 처리하고, 다른 판정으로 덮어쓰려 하면 거부한다.
     *
     * @throws IllegalArgumentException 판정값/결함코드 오류
     * @throws NoSuchElementException   진행 중 작업지시 없음
     * @throws IllegalStateException    진행 중인 검사 실적 없음 또는 판정 충돌
     */
    public JudgeOutcome judge(String vin, String result, String defectCode, String terminalId, Instant at) {
        if (!RESULT_OK.equals(result) && !RESULT_NG.equals(result)) {
            throw new IllegalArgumentException("판정값은 OK/NG: " + result);
        }
        if (RESULT_NG.equals(result) && (defectCode == null || defectCode.isBlank() || defectCode.length() > 6)) {
            throw new IllegalArgumentException("NG 판정에는 결함코드(1~6자)가 필요");
        }
        WorkOrder wo = workOrders.findFirstByVinAndStatusIn(vin, ACTIVE)
                .orElseThrow(() -> new NoSuchElementException("진행 중 작업지시 없음: " + vin));
        ProcessResult pr = results.findFirstByWoNoAndOutTimeIsNullOrderByInTimeDesc(wo.getWoNo())
                .filter(r -> INSPECTION.equals(r.getProcessCode()))
                .orElseThrow(() -> new IllegalStateException("검사 공정 진행 중이 아님: " + vin));
        if (pr.getResult() != null) {
            if (pr.getResult().equals(result)) {
                return new JudgeOutcome(wo.getWoNo(), pr.getId(), null, true);
            }
            throw new IllegalStateException("이미 " + pr.getResult() + " 판정된 검사 실적: " + vin);
        }
        pr.judge(result);
        Long defectId = null;
        if (RESULT_NG.equals(result)) {
            defectId = defects.save(new Defect(wo.getWoNo(), vin, pr.getProcessCode(), defectCode.trim(), terminalId, at))
                    .getDefectId();
        }
        return new JudgeOutcome(wo.getWoNo(), pr.getId(), defectId, false);
    }

    @Transactional(transactionManager = TX, readOnly = true)
    public List<Defect> defects(Instant from, Instant to, Defect.Status status) {
        return defects.findByDetectedAtGreaterThanEqualAndDetectedAtLessThanOrderByDefectId(from, to).stream()
                .filter(d -> status == null || d.getStatus() == status)
                .toList();
    }

    /** 수리 공정을 거치지 않은 현장 수리 등 수동 종결 */
    public Defect repairDefect(long defectId, Instant at) {
        Defect d = defects.findById(defectId).orElseThrow(() -> new NoSuchElementException("결함 없음: " + defectId));
        if (!d.repair(at)) {
            throw new IllegalStateException("이미 수리 완료된 결함: " + defectId);
        }
        return d;
    }

    @Transactional(transactionManager = TX, readOnly = true)
    public List<Inventory> inventories(String locationCode) {
        return locationCode == null ? inventories.findAll() : inventories.findByIdLocationCodeOrderByUpdatedAt(locationCode);
    }

    /** 출고: YARD 재고에서 빼고 작업지시를 SHIPPED 로 바꾼다. */
    public WorkOrder ship(String vin) {
        Inventory inv = inventories.findById(new Inventory.Key(YARD, vin))
                .orElseThrow(() -> new NoSuchElementException("출고 대기 재고 없음: " + vin));
        WorkOrder wo = workOrders.findFirstByVinAndStatusIn(vin, Set.of(WorkOrder.Status.COMPLETED))
                .orElseThrow(() -> new IllegalStateException("완료된 작업지시 없음: " + vin));
        wo.ship();
        inventories.delete(inv);
        return wo;
    }

    /**
     * 설비 상태 이력을 저장하고 설비 상태를 갱신한다.
     *
     * @return 상태가 알람으로 새로 바뀌었으면 true
     */
    public boolean recordEquipmentStatus(String equipId, int state, long counter, Instant collectedAt) {
        statusLogs.save(new EquipmentStatusLog(equipId, state, counter, collectedAt));
        String newStatus = Equipment.statusOf(state);
        return equipments.findById(equipId).map(eq -> {
            boolean becameAlarm = Equipment.ALARM.equals(newStatus) && !Equipment.ALARM.equals(eq.getStatus());
            eq.changeStatus(newStatus);
            return becameAlarm;
        }).orElse(Equipment.ALARM.equals(newStatus));
    }

    @Transactional(transactionManager = TX, readOnly = true)
    public List<Equipment> equipments() {
        return equipments.findAll();
    }

    private String lastProcessCode() {
        return processes.findAll().stream()
                .max(Comparator.comparingInt(ProcessMaster::getSeq))
                .map(ProcessMaster::getProcessCode)
                .orElse(null);
    }
}
