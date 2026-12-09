package com.smartfactory.mes;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.LocalDate;
import lombok.AccessLevel;
import lombok.Getter;
import lombok.NoArgsConstructor;

@Entity
@Table(name = "work_order")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class WorkOrder {

    public enum Status { PLANNED, IN_PROGRESS, COMPLETED, SHIPPED, CANCELED }

    @Id
    @Column(name = "wo_no", length = 20)
    private String woNo;

    @Column(nullable = false, length = 17)
    private String vin;

    @Column(nullable = false, length = 30)
    private String model;

    @Column(name = "plan_date", nullable = false)
    private LocalDate planDate;

    @Enumerated(EnumType.STRING)
    @Column(nullable = false, length = 15)
    private Status status;

    public WorkOrder(String woNo, String vin, String model, LocalDate planDate) {
        this.woNo = woNo;
        this.vin = vin;
        this.model = model;
        this.planDate = planDate;
        this.status = Status.PLANNED;
    }

    public boolean isClosed() {
        return status == Status.COMPLETED || status == Status.SHIPPED || status == Status.CANCELED;
    }

    public void start() {
        if (status == Status.PLANNED) {
            status = Status.IN_PROGRESS;
        }
    }

    public void complete() {
        status = Status.COMPLETED;
    }

    public void ship() {
        if (status != Status.COMPLETED) {
            throw new IllegalStateException("완료되지 않은 작업지시는 출고할 수 없음: " + woNo + " (" + status + ")");
        }
        status = Status.SHIPPED;
    }
}
