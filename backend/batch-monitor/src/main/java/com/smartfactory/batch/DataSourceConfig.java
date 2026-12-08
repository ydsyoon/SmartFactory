package com.smartfactory.batch;

import com.zaxxer.hikari.HikariDataSource;
import javax.sql.DataSource;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.boot.jdbc.autoconfigure.DataSourceProperties;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.Primary;
import org.springframework.jdbc.core.simple.JdbcClient;

/** ops(MariaDB, Batch 메타/점검 결과, Primary) + tag(PostgreSQL, 점검 대상) DataSource */
@Configuration
public class DataSourceConfig {

    @Bean
    @Primary
    @ConfigurationProperties("app.datasource.ops")
    public DataSourceProperties opsDataSourceProperties() {
        return new DataSourceProperties();
    }

    @Bean
    @Primary
    @ConfigurationProperties("app.datasource.ops.hikari")
    public HikariDataSource opsDataSource(@Qualifier("opsDataSourceProperties") DataSourceProperties props) {
        return props.initializeDataSourceBuilder().type(HikariDataSource.class).build();
    }

    @Bean
    @ConfigurationProperties("app.datasource.tag")
    public DataSourceProperties tagDataSourceProperties() {
        return new DataSourceProperties();
    }

    @Bean
    @ConfigurationProperties("app.datasource.tag.hikari")
    public HikariDataSource tagDataSource(@Qualifier("tagDataSourceProperties") DataSourceProperties props) {
        return props.initializeDataSourceBuilder().type(HikariDataSource.class).build();
    }

    @Bean
    @Primary
    public JdbcClient opsJdbcClient(@Qualifier("opsDataSource") DataSource ds) {
        return JdbcClient.create(ds);
    }

    @Bean
    public JdbcClient tagJdbcClient(@Qualifier("tagDataSource") DataSource ds) {
        return JdbcClient.create(ds);
    }
}
