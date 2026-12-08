package com.smartfactory.core.ops;

import java.time.LocalDateTime;
import java.util.List;
import org.apache.ibatis.annotations.Insert;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Options;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;
import org.apache.ibatis.annotations.Update;

@Mapper
public interface AlarmMapper {

    record Alarm(Long alarmId, String level, String source, String message, String ackYn, LocalDateTime createdAt) {
    }

    final class NewAlarm {
        public Long alarmId;
        public String level;
        public String source;
        public String message;

        public NewAlarm(String level, String source, String message) {
            this.level = level;
            this.source = source;
            this.message = message;
        }
    }

    @Select("SELECT COUNT(*) FROM alarm WHERE ack_yn = 'N'")
    int countUnacknowledged();

    @Insert("INSERT INTO alarm (level, source, message) VALUES (#{level}, #{source}, #{message})")
    @Options(useGeneratedKeys = true, keyProperty = "alarmId", keyColumn = "alarm_id")
    int insert(NewAlarm alarm);

    @Select("""
            <script>
            SELECT alarm_id, level, source, message, ack_yn, created_at FROM alarm
            <where><if test="ackYn != null">ack_yn = #{ackYn}</if></where>
            ORDER BY alarm_id DESC LIMIT #{limit}
            </script>""")
    List<Alarm> findRecent(@Param("ackYn") String ackYn, @Param("limit") int limit);

    @Update("UPDATE alarm SET ack_yn = 'Y' WHERE alarm_id = #{alarmId} AND ack_yn = 'N'")
    int acknowledge(@Param("alarmId") long alarmId);
}
