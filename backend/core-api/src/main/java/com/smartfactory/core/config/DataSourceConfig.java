package com.smartfactory.core.config;

import com.zaxxer.hikari.HikariDataSource;
import javax.sql.DataSource;
import org.flywaydb.core.Flyway;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.boot.jdbc.autoconfigure.DataSourceProperties;
import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.Primary;

/**
 * DB 3종 DataSource 및 DB별 Flyway 마이그레이션.
 * tag=PostgreSQL(스마트태그), mes=MySQL(MES), ops=MariaDB(인터페이스/운영)
 */
@Configuration
public class DataSourceConfig {

    @Bean
    @Primary
    @ConfigurationProperties("app.datasource.tag")
    public DataSourceProperties tagDataSourceProperties() {
        return new DataSourceProperties();
    }

    @Bean
    @Primary
    @ConfigurationProperties("app.datasource.tag.hikari")
    public HikariDataSource tagDataSource(@Qualifier("tagDataSourceProperties") DataSourceProperties props) {
        return props.initializeDataSourceBuilder().type(HikariDataSource.class).build();
    }

    @Bean
    @ConfigurationProperties("app.datasource.mes")
    public DataSourceProperties mesDataSourceProperties() {
        return new DataSourceProperties();
    }

    @Bean
    @ConfigurationProperties("app.datasource.mes.hikari")
    public HikariDataSource mesDataSource(@Qualifier("mesDataSourceProperties") DataSourceProperties props) {
        return props.initializeDataSourceBuilder().type(HikariDataSource.class).build();
    }

    @Bean
    @ConfigurationProperties("app.datasource.ops")
    public DataSourceProperties opsDataSourceProperties() {
        return new DataSourceProperties();
    }

    @Bean
    @ConfigurationProperties("app.datasource.ops.hikari")
    public HikariDataSource opsDataSource(@Qualifier("opsDataSourceProperties") DataSourceProperties props) {
        return props.initializeDataSourceBuilder().type(HikariDataSource.class).build();
    }

    @Bean(initMethod = "migrate")
    public Flyway tagFlyway(@Qualifier("tagDataSource") DataSource ds) {
        return flyway(ds, "tag");
    }

    @Bean(initMethod = "migrate")
    public Flyway mesFlyway(@Qualifier("mesDataSource") DataSource ds) {
        return flyway(ds, "mes");
    }

    @Bean(initMethod = "migrate")
    public Flyway opsFlyway(@Qualifier("opsDataSource") DataSource ds) {
        return flyway(ds, "ops");
    }

    private static Flyway flyway(DataSource ds, String name) {
        return Flyway.configure()
                .dataSource(ds)
                .locations("classpath:db/migration/" + name)
                .baselineOnMigrate(true)
                .load();
    }
}
