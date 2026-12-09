package com.smartfactory.mes;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.GeneratedValue;
import jakarta.persistence.GenerationType;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.Instant;
import lombok.AccessLevel;
import lombok.Getter;
import lombok.NoArgsConstructor;

/** 검사 NG 판정으로 등록되는 결함. 수리 공정(REPAIR)을 통과하면 REPAIRED 로 종결된다. */
@Entity
@Table(name = "defect")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class Defect {

    public enum Status { OPEN, REPAIRED }

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    @Column(name = "defect_id")
    private Long defectId;

    @Column(name = "wo_no", nullable = false, length = 20)
    private String woNo;

    @Column(nullable = false, length = 17)
    private String vin;

    @Column(name = "process_code", nullable = false, length = 20)
    private String processCode;

    @Column(name = "defect_code", nullable = false, length = 6)
    private String defectCode;

    @Column(name = "terminal_id", length = 10)
    private String terminalId;

    @Enumerated(EnumType.STRING)
    @Column(nullable = false, length = 10)
    private Status status;

    @Column(name = "detected_at", nullable = false)
    private Instant detectedAt;

    @Column(name = "repaired_at")
    private Instant repairedAt;

    public Defect(String woNo, String vin, String processCode, String defectCode, String terminalId,
                  Instant detectedAt) {
        this.woNo = woNo;
        this.vin = vin;
        this.processCode = processCode;
        this.defectCode = defectCode;
        this.terminalId = terminalId;
        this.status = Status.OPEN;
        this.detectedAt = detectedAt;
    }

    /** @return 상태가 바뀌었으면 true (이미 수리 완료면 false) */
    public boolean repair(Instant at) {
        if (status == Status.REPAIRED) {
            return false;
        }
        status = Status.REPAIRED;
        repairedAt = at;
        return true;
    }
}
