package com.smartfactory.mes;

import java.time.Instant;
import java.util.List;
import java.util.Optional;
import org.springframework.data.jpa.repository.JpaRepository;

public interface ProcessResultRepository extends JpaRepository<ProcessResult, Long> {

    Optional<ProcessResult> findFirstByWoNoAndOutTimeIsNullOrderByInTimeDesc(String woNo);

    List<ProcessResult> findByInTimeGreaterThanEqualAndInTimeLessThanOrderByInTime(Instant from, Instant to);

    List<ProcessResult> findByOutTimeGreaterThanEqualAndOutTimeLessThanOrderByOutTime(Instant from, Instant to);

    List<ProcessResult> findByVinAndProcessCodeAndOutTimeIsNotNullOrderByInTime(String vin, String processCode);
}
