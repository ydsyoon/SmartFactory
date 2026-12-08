package com.smartfactory.eai;

import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.boot.context.properties.ConfigurationPropertiesScan;
import org.springframework.resilience.annotation.EnableResilientMethods;

/** @Retryable / @ConcurrencyLimit : Spring Framework 7 내장 Resilience 기능 사용 */
@EnableResilientMethods
@SpringBootApplication
@ConfigurationPropertiesScan
public class EaiHubApplication {

    public static void main(String[] args) {
        SpringApplication.run(EaiHubApplication.class, args);
    }
}
