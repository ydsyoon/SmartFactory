package com.smartfactory.core.tag;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import lombok.AccessLevel;
import lombok.Getter;
import lombok.NoArgsConstructor;

@Entity
@Table(name = "tag")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class Tag {

    public enum Type { RFID, UWB }

    public enum Status { ACTIVE, INACTIVE, LOST }

    @Id
    @Column(name = "tag_id", length = 16)
    private String tagId;

    @Enumerated(EnumType.STRING)
    @Column(name = "tag_type", nullable = false, length = 10)
    private Type tagType;

    private Short battery;

    @Enumerated(EnumType.STRING)
    @Column(nullable = false, length = 10)
    private Status status;

    @Column(name = "last_seen_at")
    private OffsetDateTime lastSeenAt;

    public Tag(String tagId, Type tagType) {
        this.tagId = tagId;
        this.tagType = tagType;
        this.status = Status.ACTIVE;
    }

    public void changeBattery(Short battery) {
        if (battery != null && (battery < 0 || battery > 100)) {
            throw new IllegalArgumentException("배터리는 0~100: " + battery);
        }
        this.battery = battery;
    }
}
