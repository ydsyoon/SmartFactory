package com.smartfactory.mes;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.GeneratedValue;
import jakarta.persistence.GenerationType;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.Instant;
import lombok.AccessLevel;
import lombok.Getter;
import lombok.NoArgsConstructor;

@Entity
@Table(name = "process_result")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class ProcessResult {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(name = "wo_no", nullable = false, length = 20)
    private String woNo;

    @Column(nullable = false, length = 17)
    private String vin;

    @Column(name = "process_code", nullable = false, length = 20)
    private String processCode;

    @Column(name = "in_time", nullable = false)
    private Instant inTime;

    @Column(name = "out_time")
    private Instant outTime;

    @Column(length = 2)
    private String result;

    public ProcessResult(String woNo, String vin, String processCode, Instant inTime) {
        this.woNo = woNo;
        this.vin = vin;
        this.processCode = processCode;
        this.inTime = inTime;
    }

    public void out(Instant outTime, String result) {
        this.outTime = outTime;
        this.result = result;
    }

    /** 진행 중(Out 전) 실적에 검사 판정을 기록한다. Out 시 이 판정이 최종 결과가 된다. */
    public void judge(String result) {
        this.result = result;
    }
}
