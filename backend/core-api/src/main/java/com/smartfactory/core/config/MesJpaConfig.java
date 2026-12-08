package com.smartfactory.core.config;

import jakarta.persistence.EntityManagerFactory;
import javax.sql.DataSource;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.boot.jpa.EntityManagerFactoryBuilder;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.DependsOn;
import org.springframework.data.jpa.repository.config.EnableJpaRepositories;
import org.springframework.orm.jpa.JpaTransactionManager;
import org.springframework.orm.jpa.LocalContainerEntityManagerFactoryBean;
import org.springframework.transaction.PlatformTransactionManager;

/** MySQL(mes_db) JPA 설정 - mes-lite 모듈 엔티티/리포지토리. */
@Configuration
@EnableJpaRepositories(
        basePackages = "com.smartfactory.mes",
        entityManagerFactoryRef = "mesEntityManagerFactory",
        transactionManagerRef = "mesTransactionManager")
public class MesJpaConfig {

    @Bean
    @DependsOn("mesFlyway")
    public LocalContainerEntityManagerFactoryBean mesEntityManagerFactory(
            EntityManagerFactoryBuilder builder, @Qualifier("mesDataSource") DataSource ds) {
        return builder.dataSource(ds).packages("com.smartfactory.mes").persistenceUnit("mes").build();
    }

    @Bean
    public PlatformTransactionManager mesTransactionManager(
            @Qualifier("mesEntityManagerFactory") EntityManagerFactory emf) {
        return new JpaTransactionManager(emf);
    }
}
