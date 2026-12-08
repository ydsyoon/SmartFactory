package com.smartfactory.batch;

import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.boot.context.properties.ConfigurationPropertiesScan;

@SpringBootApplication
@ConfigurationPropertiesScan
public class BatchMonitorApplication {

    public static void main(String[] args) {
        SpringApplication.run(BatchMonitorApplication.class, args);
    }
}
