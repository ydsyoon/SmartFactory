package com.smartfactory.core.ops;

import java.util.List;
import org.apache.ibatis.annotations.Insert;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;
import org.apache.ibatis.annotations.Update;

@Mapper
public interface OutboxMapper {

    record OutboxEvent(String eventId, String aggregateType, String payload) {
    }

    @Insert("INSERT INTO outbox_event (event_id, aggregate_type, payload) VALUES (#{eventId}, #{aggregateType}, #{payload})")
    int insert(OutboxEvent event);

    @Select("SELECT event_id, aggregate_type, payload FROM outbox_event WHERE published = 0 ORDER BY created_at LIMIT #{limit}")
    List<OutboxEvent> findUnpublished(@Param("limit") int limit);

    @Update("UPDATE outbox_event SET published = 1 WHERE event_id = #{eventId}")
    int markPublished(@Param("eventId") String eventId);

    @Select("SELECT COUNT(*) FROM outbox_event WHERE published = 0")
    int countUnpublished();
}
