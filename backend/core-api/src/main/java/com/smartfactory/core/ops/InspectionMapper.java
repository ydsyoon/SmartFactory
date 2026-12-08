package com.smartfactory.core.ops;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.List;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;

@Mapper
public interface InspectionMapper {

    record InspectionResult(Long id, LocalDate checkDate, String checkItem, String result, String detail,
                            LocalDateTime createdAt) {
    }

    @Select("""
            SELECT id, check_date, check_item, result, detail, created_at FROM inspection_result
            WHERE check_date = #{date} ORDER BY id""")
    List<InspectionResult> findByDate(@Param("date") LocalDate date);
}
