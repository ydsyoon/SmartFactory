package com.smartfactory.mes;

import java.time.LocalDate;
import java.util.Collection;
import java.util.List;
import java.util.Optional;
import org.springframework.data.jpa.repository.JpaRepository;

public interface WorkOrderRepository extends JpaRepository<WorkOrder, String> {

    Optional<WorkOrder> findFirstByVinAndStatusIn(String vin, Collection<WorkOrder.Status> statuses);

    List<WorkOrder> findByPlanDateOrderByWoNo(LocalDate planDate);

    boolean existsByVin(String vin);
}
