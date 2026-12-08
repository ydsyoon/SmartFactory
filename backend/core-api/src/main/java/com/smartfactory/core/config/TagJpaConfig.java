package com.smartfactory.core.config;

import jakarta.persistence.EntityManagerFactory;
import javax.sql.DataSource;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.boot.jpa.EntityManagerFactoryBuilder;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.DependsOn;
import org.springframework.context.annotation.Primary;
import org.springframework.data.jpa.repository.config.EnableJpaRepositories;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.orm.jpa.JpaTransactionManager;
import org.springframework.orm.jpa.LocalContainerEntityManagerFactoryBean;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

/** PostgreSQL(tag_db) JPA 설정 - 기본(Primary) 영속성 유닛. */
@Configuration
@EnableJpaRepositories(
        basePackages = "com.smartfactory.core.tag",
        entityManagerFactoryRef = "tagEntityManagerFactory",
        transactionManagerRef = "tagTransactionManager")
public class TagJpaConfig {

    @Bean
    @Primary
    @DependsOn("tagFlyway")
    public LocalContainerEntityManagerFactoryBean tagEntityManagerFactory(
            EntityManagerFactoryBuilder builder, @Qualifier("tagDataSource") DataSource ds) {
        return builder.dataSource(ds).packages("com.smartfactory.core.tag").persistenceUnit("tag").build();
    }

    @Bean
    @Primary
    public PlatformTransactionManager tagTransactionManager(
            @Qualifier("tagEntityManagerFactory") EntityManagerFactory emf) {
        return new JpaTransactionManager(emf);
    }

    @Bean
    public JdbcClient tagJdbcClient(@Qualifier("tagDataSource") DataSource ds) {
        return JdbcClient.create(ds);
    }

    @Bean
    public TransactionTemplate tagTransactionTemplate(
            @Qualifier("tagTransactionManager") PlatformTransactionManager tm) {
        return new TransactionTemplate(tm);
    }
}
