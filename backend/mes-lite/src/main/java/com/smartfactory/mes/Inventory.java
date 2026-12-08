package com.smartfactory.mes;

import jakarta.persistence.Column;
import jakarta.persistence.Embeddable;
import jakarta.persistence.EmbeddedId;
import jakarta.persistence.Entity;
import jakarta.persistence.Table;
import java.io.Serializable;
import java.time.Instant;
import lombok.AccessLevel;
import lombok.AllArgsConstructor;
import lombok.EqualsAndHashCode;
import lombok.Getter;
import lombok.NoArgsConstructor;

@Entity
@Table(name = "inventory")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class Inventory {

    @Embeddable
    @Getter
    @NoArgsConstructor(access = AccessLevel.PROTECTED)
    @AllArgsConstructor
    @EqualsAndHashCode
    public static class Key implements Serializable {
        @Column(name = "location_code", length = 20)
        private String locationCode;
        @Column(length = 17)
        private String vin;
    }

    @EmbeddedId
    private Key id;

    @Column(nullable = false)
    private int qty;

    @Column(name = "updated_at", nullable = false)
    private Instant updatedAt;

    public Inventory(String locationCode, String vin, int qty) {
        this.id = new Key(locationCode, vin);
        this.qty = qty;
        this.updatedAt = Instant.now();
    }
}
