package com.smartfactory.core.ops;

import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Select;

@Mapper
public interface AlarmMapper {

    @Select("SELECT COUNT(*) FROM alarm WHERE ack_yn = 'N'")
    int countUnacknowledged();
}
