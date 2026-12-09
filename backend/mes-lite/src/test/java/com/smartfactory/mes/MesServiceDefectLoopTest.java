package com.smartfactory.mes;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

import com.smartfactory.common.message.ProcessCompletedEvent;
import java.time.Instant;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collection;
import java.util.List;
import java.util.NoSuchElementException;
import java.util.Optional;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

/** 검사 NG → 수리 → 재검사 OK → 완료 → 출고 루프 */
class MesServiceDefectLoopTest {

    private static final String VIN = "KMHNG000000000001";
    private static final Instant T0 = Instant.parse("2026-05-01T00:00:00Z");

    private final WorkOrderRepository workOrders = mock(WorkOrderRepository.class);
    private final ProcessResultRepository results = mock(ProcessResultRepository.class);
    private final ProcessMasterRepository processes = mock(ProcessMasterRepository.class);
    private final InventoryRepository inventories = mock(InventoryRepository.class);
    private final DefectRepository defects = mock(DefectRepository.class);
    private final MesService service = new MesService(workOrders, results, processes,
            mock(EquipmentRepository.class), mock(EquipmentStatusLogRepository.class), inventories, defects);

    private final WorkOrder wo = new WorkOrder("WO-NG-1", VIN, "IONIQ", LocalDate.of(2026, 5, 1));
    private final List<Defect> savedDefects = new ArrayList<>();
    private ProcessResult open;

    @BeforeEach
    void setUp() {
        when(workOrders.findFirstByVinAndStatusIn(eq(VIN), any()))
                .thenAnswer(inv -> ((Collection<?>) inv.getArgument(1)).contains(wo.getStatus())
                        ? Optional.of(wo) : Optional.empty());
        when(results.findFirstByWoNoAndOutTimeIsNullOrderByInTimeDesc("WO-NG-1"))
                .thenAnswer(inv -> Optional.ofNullable(open).filter(r -> r.getOutTime() == null));
        when(results.save(any())).thenAnswer(inv -> open = inv.getArgument(0));
        when(defects.save(any())).thenAnswer(inv -> {
            savedDefects.add(inv.getArgument(0));
            return inv.getArgument(0);
        });
        when(defects.findByVinAndStatus(VIN, Defect.Status.OPEN)).thenAnswer(inv ->
                savedDefects.stream().filter(d -> d.getStatus() == Defect.Status.OPEN).toList());
        ProcessMaster insp = mock(ProcessMaster.class);
        when(insp.getProcessCode()).thenReturn("INSP");
        when(insp.getSeq()).thenReturn(40);
        ProcessMaster repair = mock(ProcessMaster.class);
        when(repair.getProcessCode()).thenReturn("REPAIR");
        when(repair.getSeq()).thenReturn(35);
        when(processes.findAll()).thenReturn(List.of(repair, insp));
    }

    @Test
    void ngIsRepairedAndReinspectedBeforeCompletion() {
        service.changeProcess(VIN, "INSP", T0);

        MesService.JudgeOutcome ng = service.judge(VIN, "NG", "PT01", "PDA-01", T0.plusSeconds(10));
        assertThat(ng.duplicate()).isFalse();
        assertThat(savedDefects).singleElement().satisfies(d -> {
            assertThat(d.getDefectCode()).isEqualTo("PT01");
            assertThat(d.getTerminalId()).isEqualTo("PDA-01");
        });
        assertThat(service.judge(VIN, "NG", "PT01", "PDA-01", T0.plusSeconds(11)).duplicate()).isTrue();
        assertThatThrownBy(() -> service.judge(VIN, "OK", null, "PDA-01", T0.plusSeconds(12)))
                .isInstanceOf(IllegalStateException.class);

        Optional<ProcessCompletedEvent> leftNg = service.changeProcess(VIN, "REPAIR", T0.plusSeconds(20));
        assertThat(leftNg).get().extracting(ProcessCompletedEvent::result).isEqualTo("NG");
        assertThat(wo.getStatus()).isEqualTo(WorkOrder.Status.IN_PROGRESS);

        service.changeProcess(VIN, "INSP", T0.plusSeconds(60));
        assertThat(savedDefects.getFirst().getStatus()).isEqualTo(Defect.Status.REPAIRED);
        assertThat(savedDefects.getFirst().getRepairedAt()).isEqualTo(T0.plusSeconds(60));

        service.judge(VIN, "OK", null, "PDA-01", T0.plusSeconds(70));
        Optional<ProcessCompletedEvent> done = service.changeProcess(VIN, null, T0.plusSeconds(80));
        assertThat(done).get().extracting(ProcessCompletedEvent::result).isEqualTo("OK");
        assertThat(wo.getStatus()).isEqualTo(WorkOrder.Status.COMPLETED);
        verify(inventories).save(any(Inventory.class));
    }

    @Test
    void ngVehicleLeavingLineIsNotCompleted() {
        service.changeProcess(VIN, "INSP", T0);
        service.judge(VIN, "NG", "BD02", "PDA-01", T0.plusSeconds(5));

        service.changeProcess(VIN, null, T0.plusSeconds(10));

        assertThat(wo.getStatus()).isEqualTo(WorkOrder.Status.IN_PROGRESS);
        verify(inventories, never()).save(any());
    }

    @Test
    void okWithUnrepairedDefectIsNotCompleted() {
        service.changeProcess(VIN, "INSP", T0);
        service.judge(VIN, "NG", "BD02", "PDA-01", T0.plusSeconds(5));
        service.changeProcess(VIN, "TRIM", T0.plusSeconds(10));
        service.changeProcess(VIN, "INSP", T0.plusSeconds(20));
        service.judge(VIN, "OK", null, "PDA-01", T0.plusSeconds(25));

        service.changeProcess(VIN, null, T0.plusSeconds(30));

        assertThat(wo.getStatus()).isEqualTo(WorkOrder.Status.IN_PROGRESS);
        verify(inventories, never()).save(any());
    }

    @Test
    void judgeRequiresInspectionInProgressAndDefectCodeForNg() {
        service.changeProcess(VIN, "TRIM", T0);
        assertThatThrownBy(() -> service.judge(VIN, "OK", null, "PDA-01", T0))
                .isInstanceOf(IllegalStateException.class);
        assertThatThrownBy(() -> service.judge(VIN, "NG", " ", "PDA-01", T0))
                .isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> service.judge(VIN, "XX", null, "PDA-01", T0))
                .isInstanceOf(IllegalArgumentException.class);
    }

    @Test
    void shipMovesCompletedOrderOutOfYard() {
        wo.complete();
        Inventory yard = new Inventory(MesService.YARD, VIN, 1);
        when(inventories.findById(any())).thenReturn(Optional.of(yard));

        assertThat(service.ship(VIN).getStatus()).isEqualTo(WorkOrder.Status.SHIPPED);
        verify(inventories).delete(yard);
        assertThat(wo.isClosed()).isTrue();
    }

    @Test
    void shipWithoutYardStockIsRejected() {
        when(inventories.findById(any())).thenReturn(Optional.empty());
        assertThatThrownBy(() -> service.ship(VIN)).isInstanceOf(NoSuchElementException.class);
    }
}
