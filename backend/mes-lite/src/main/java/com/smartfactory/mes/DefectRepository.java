package com.smartfactory.mes;

import java.time.Instant;
import java.util.List;
import org.springframework.data.jpa.repository.JpaRepository;

public interface DefectRepository extends JpaRepository<Defect, Long> {

    List<Defect> findByVinAndStatus(String vin, Defect.Status status);

    long countByStatus(Defect.Status status);

    List<Defect> findByDetectedAtGreaterThanEqualAndDetectedAtLessThanOrderByDefectId(Instant from, Instant to);
}
