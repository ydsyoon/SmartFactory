package com.smartfactory.core.config;

import javax.sql.DataSource;
import org.apache.ibatis.session.SqlSessionFactory;
import org.mybatis.spring.SqlSessionFactoryBean;
import org.mybatis.spring.SqlSessionTemplate;
import org.mybatis.spring.annotation.MapperScan;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.DependsOn;
import org.springframework.jdbc.datasource.DataSourceTransactionManager;
import org.springframework.transaction.PlatformTransactionManager;

/** MariaDB(ops_db) MyBatis 설정 - 인터페이스 이력/알람/점검 조회. */
@Configuration
@MapperScan(basePackages = "com.smartfactory.core.ops", sqlSessionTemplateRef = "opsSqlSessionTemplate")
public class OpsMyBatisConfig {

    @Bean
    @DependsOn("opsFlyway")
    public SqlSessionFactory opsSqlSessionFactory(@Qualifier("opsDataSource") DataSource ds) throws Exception {
        SqlSessionFactoryBean factory = new SqlSessionFactoryBean();
        factory.setDataSource(ds);
        org.apache.ibatis.session.Configuration conf = new org.apache.ibatis.session.Configuration();
        conf.setMapUnderscoreToCamelCase(true);
        factory.setConfiguration(conf);
        return factory.getObject();
    }

    @Bean
    public SqlSessionTemplate opsSqlSessionTemplate(@Qualifier("opsSqlSessionFactory") SqlSessionFactory factory) {
        return new SqlSessionTemplate(factory);
    }

    @Bean
    public PlatformTransactionManager opsTransactionManager(@Qualifier("opsDataSource") DataSource ds) {
        return new DataSourceTransactionManager(ds);
    }
}
