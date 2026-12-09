package com.smartfactory.core.ops;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.List;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;

@Mapper
public interface InspectionMapper {

    record InspectionResult(Long id, LocalDate checkDate, String period, String checkItem, String result,
                            String detail, LocalDateTime createdAt) {
    }

    /** @param period DAILY/WEEKLY, null 이면 전체 */
    @Select("""
            <script>
            SELECT id, check_date, period, check_item, result, detail, created_at FROM inspection_result
            WHERE check_date = #{date}<if test="period != null"> AND period = #{period}</if> ORDER BY id
            </script>""")
    List<InspectionResult> findByDate(@Param("date") LocalDate date, @Param("period") String period);
}
