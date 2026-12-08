package com.smartfactory.mes;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import lombok.AccessLevel;
import lombok.Getter;
import lombok.NoArgsConstructor;

@Entity
@Table(name = "process_master")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class ProcessMaster {

    @Id
    @Column(name = "process_code", length = 20)
    private String processCode;

    @Column(nullable = false, length = 100)
    private String name;

    @Column(nullable = false)
    private int seq;

    @Column(name = "line_id", nullable = false, length = 20)
    private String lineId;
}
