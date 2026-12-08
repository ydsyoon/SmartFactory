package com.smartfactory.mes;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;
import lombok.AccessLevel;
import lombok.Getter;
import lombok.NoArgsConstructor;

@Entity
@Table(name = "equipment")
@Getter
@NoArgsConstructor(access = AccessLevel.PROTECTED)
public class Equipment {

    public static final String STOP = "STOP";
    public static final String RUN = "RUN";
    public static final String ALARM = "ALARM";

    @Id
    @Column(name = "equip_id", length = 20)
    private String equipId;

    @Column(name = "process_code", nullable = false, length = 20)
    private String processCode;

    @Column(name = "plc_ip", nullable = false, length = 45)
    private String plcIp;

    @JdbcTypeCode(SqlTypes.JSON)
    @Column(name = "register_map")
    private String registerMap;

    @Column(nullable = false, length = 10)
    private String status;

    /** PLC 상태 레지스터 값(0=정지, 1=가동, 2=알람) → 상태 코드 */
    public static String statusOf(int state) {
        return switch (state) {
            case 1 -> RUN;
            case 2 -> ALARM;
            default -> STOP;
        };
    }

    public void changeStatus(String status) {
        this.status = status;
    }
}
