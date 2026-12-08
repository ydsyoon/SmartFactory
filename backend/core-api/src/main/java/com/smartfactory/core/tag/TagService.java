package com.smartfactory.core.tag;

import com.smartfactory.mes.MesService;
import com.smartfactory.mes.WorkOrder;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.NoSuchElementException;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** 태그 등록, 태그-차량(VIN) 매핑/해제. */
@Service
@Transactional(transactionManager = "tagTransactionManager")
public class TagService {

    public record TagView(String tagId, String tagType, Short battery, String status, OffsetDateTime lastSeenAt,
                          String vin) {
    }

    private final TagRepository tags;
    private final JdbcClient jdbc;
    private final MesService mesService;

    public TagService(TagRepository tags, @Qualifier("tagJdbcClient") JdbcClient jdbc, MesService mesService) {
        this.tags = tags;
        this.jdbc = jdbc;
        this.mesService = mesService;
    }

    @Transactional(transactionManager = "tagTransactionManager", readOnly = true)
    public List<TagView> list() {
        return jdbc.sql("""
                        SELECT t.tag_id, t.tag_type, t.battery, t.status, t.last_seen_at, m.vin
                        FROM tag t LEFT JOIN tag_vehicle_map m ON m.tag_id = t.tag_id AND m.unmapped_at IS NULL
                        ORDER BY t.tag_id""")
                .query((rs, n) -> new TagView(rs.getString("tag_id"), rs.getString("tag_type"),
                        rs.getObject("battery") == null ? null : rs.getShort("battery"), rs.getString("status"),
                        rs.getObject("last_seen_at", OffsetDateTime.class), rs.getString("vin")))
                .list();
    }

    public Tag register(String tagId, Tag.Type type, Short battery) {
        if (tags.existsById(tagId)) {
            throw new IllegalStateException("이미 등록된 태그: " + tagId);
        }
        Tag tag = new Tag(tagId, type);
        tag.changeBattery(battery);
        return tags.save(tag);
    }

    /** 차체 투입 시 태그와 VIN 을 매핑한다. VIN 은 진행 중인 MES 작업지시가 있어야 한다. */
    public void map(String tagId, String vin) {
        Tag tag = tags.findById(tagId).orElseThrow(() -> new NoSuchElementException("태그 없음: " + tagId));
        if (tag.getStatus() != Tag.Status.ACTIVE) {
            throw new IllegalStateException("사용할 수 없는 태그 상태: " + tag.getStatus());
        }
        WorkOrder wo = mesService.activeWorkOrder(vin)
                .orElseThrow(() -> new IllegalStateException("진행 중인 작업지시가 없는 VIN: " + vin));
        jdbc.sql("INSERT INTO vehicle (vin, model) VALUES (?, ?) ON CONFLICT (vin) DO NOTHING")
                .params(vin, wo.getModel()).update();
        Integer vinMapped = jdbc.sql("SELECT COUNT(*) FROM tag_vehicle_map WHERE vin = ? AND unmapped_at IS NULL")
                .param(vin).query(Integer.class).single();
        if (vinMapped > 0) {
            throw new IllegalStateException("이미 태그가 매핑된 VIN: " + vin);
        }
        try {
            jdbc.sql("INSERT INTO tag_vehicle_map (tag_id, vin) VALUES (?, ?)").params(tagId, vin).update();
        } catch (DuplicateKeyException e) {
            throw new IllegalStateException("이미 다른 차량에 매핑된 태그: " + tagId, e);
        }
    }

    public void unmap(String tagId) {
        int n = jdbc.sql("UPDATE tag_vehicle_map SET unmapped_at = now() WHERE tag_id = ? AND unmapped_at IS NULL")
                .param(tagId).update();
        if (n == 0) {
            throw new NoSuchElementException("매핑되지 않은 태그: " + tagId);
        }
    }
}
