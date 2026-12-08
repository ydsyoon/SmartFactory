package com.smartfactory.gateway;

import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.boot.context.properties.ConfigurationPropertiesScan;

@SpringBootApplication
@ConfigurationPropertiesScan
public class TagGatewayApplication {

    public static void main(String[] args) {
        SpringApplication.run(TagGatewayApplication.class, args);
    }
}
