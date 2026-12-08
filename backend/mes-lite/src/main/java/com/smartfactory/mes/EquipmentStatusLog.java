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
@Table(name = "equipment_status_log")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class EquipmentStatusLog {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(name = "equip_id", nullable = false, length = 20)
    private String equipId;

    @Column(nullable = false)
    private int state;

    @Column(nullable = false)
    private long counter;

    @Column(name = "collected_at", nullable = false)
    private Instant collectedAt;

    public EquipmentStatusLog(String equipId, int state, long counter, Instant collectedAt) {
        this.equipId = equipId;
        this.state = state;
        this.counter = counter;
        this.collectedAt = collectedAt;
    }
}
