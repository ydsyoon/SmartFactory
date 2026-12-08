package com.smartfactory.mes;

import com.smartfactory.common.message.ProcessCompletedEvent;
import java.time.Instant;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.EnumSet;
import java.util.List;
import java.util.Optional;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** MES-Lite 업무 서비스: 작업지시, 공정 In/Out 실적, 설비 상태, 재고. */
@Service
@Transactional(transactionManager = MesService.TX)
public class MesService {

    public static final String TX = "mesTransactionManager";
    public static final String RESULT_OK = "OK";
    /** 최종 공정 완료 차량의 출고 대기 재고 위치 */
    public static final String YARD = "YARD";

    private static final EnumSet<WorkOrder.Status> ACTIVE = EnumSet.of(WorkOrder.Status.PLANNED, WorkOrder.Status.IN_PROGRESS);

    private final WorkOrderRepository workOrders;
    private final ProcessResultRepository results;
    private final ProcessMasterRepository processes;
    private final EquipmentRepository equipments;
    private final EquipmentStatusLogRepository statusLogs;
    private final InventoryRepository inventories;

    public MesService(WorkOrderRepository workOrders, ProcessResultRepository results, ProcessMasterRepository processes,
                      EquipmentRepository equipments, EquipmentStatusLogRepository statusLogs,
                      InventoryRepository inventories) {
        this.workOrders = workOrders;
        this.results = results;
        this.processes = processes;
        this.equipments = equipments;
        this.statusLogs = statusLogs;
        this.inventories = inventories;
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
     * 진행 중인 공정을 Out(OK) 처리하고, 새 공정이 있으면 In 실적을 만든다.
     * 마지막 공정을 벗어나면 작업지시를 완료하고 출고 대기 재고(YARD)에 넣는다.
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
            pr.out(at, RESULT_OK);
            completed = new ProcessCompletedEvent(UUID.randomUUID().toString(), wo.getWoNo(), wo.getVin(),
                    wo.getModel(), pr.getProcessCode(), pr.getInTime(), at, RESULT_OK);
            if (newProcessCode == null && pr.getProcessCode().equals(lastProcessCode())) {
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
