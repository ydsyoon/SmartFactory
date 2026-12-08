package com.smartfactory.core.ops;

import org.apache.ibatis.annotations.Insert;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;

@Mapper
public interface AuditLogMapper {

    @Insert("INSERT INTO audit_log (user_id, action, target, ip) VALUES (#{userId}, #{action}, #{target}, #{ip})")
    int insert(@Param("userId") String userId, @Param("action") String action, @Param("target") String target,
               @Param("ip") String ip);
}
