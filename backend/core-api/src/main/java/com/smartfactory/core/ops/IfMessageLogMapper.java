package com.smartfactory.core.ops;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;
import org.apache.ibatis.annotations.Update;

@Mapper
public interface IfMessageLogMapper {

    record IfMessageLog(Long ifId, String direction, String targetSystem, String payload, String status,
                        Integer retryCnt, String errorMessage, LocalDateTime createdAt) {
    }

    @Select("""
            <script>
            SELECT if_id, direction, target_system, payload, status, retry_cnt, error_message, created_at
            FROM if_message_log
            <where><if test="status != null">status = #{status}</if></where>
            ORDER BY if_id DESC LIMIT #{limit}
            </script>""")
    List<IfMessageLog> findRecent(@Param("status") String status, @Param("limit") int limit);

    @Select("""
            SELECT if_id, direction, target_system, payload, status, retry_cnt, error_message, created_at
            FROM if_message_log WHERE if_id = #{ifId}""")
    Optional<IfMessageLog> findById(@Param("ifId") long ifId);

    @Update("UPDATE if_message_log SET status = #{to} WHERE if_id = #{ifId} AND status = #{from}")
    int changeStatus(@Param("ifId") long ifId, @Param("from") String from, @Param("to") String to);
}
