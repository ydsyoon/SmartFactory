package com.smartfactory.plc;

import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.scheduling.annotation.EnableScheduling;

@EnableScheduling
@SpringBootApplication
public class PlcConnectorApplication {

    public static void main(String[] args) {
        SpringApplication.run(PlcConnectorApplication.class, args);
    }
}
