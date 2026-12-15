package com.smartfactory.simulator;

import java.time.LocalDate;
import java.time.ZoneId;
import java.util.Map;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.stereotype.Component;
import org.springframework.web.client.HttpClientErrorException;
import org.springframework.web.client.RestClient;

@Component
public class CoreApiBootstrap {

    private static final Logger log = LoggerFactory.getLogger(CoreApiBootstrap.class);
    private static final ZoneId KST = ZoneId.of("Asia/Seoul");

    private final SimulatorProperties props;
    private final VehicleFleet fleet;
    private final RestClient.Builder builder;
    private RestClient api;

    public CoreApiBootstrap(SimulatorProperties props, VehicleFleet fleet, RestClient.Builder builder) {
        this.props = props;
        this.fleet = fleet;
        this.builder = builder;
    }

    public void run() {
        for (VehicleFleet.Vehicle v : fleet.vehicles()) {
            register(v);
        }
        log.info("부트스트랩 완료: 차량 {}대 작업지시/태그/매핑 생성", fleet.vehicles().size());
    }

    public synchronized void register(VehicleFleet.Vehicle v) {
        try {
            register(api(), v);
        } catch (HttpClientErrorException.Unauthorized e) {
            api = null;
            register(api(), v);
        }
    }

    private RestClient api() {
        if (api == null) {
            SimulatorProperties.Bootstrap b = props.bootstrap();
            RestClient anonymous = builder.clone().baseUrl(b.coreApiUrl()).build();
            Map<?, ?> token = anonymous.post().uri("/api/auth/token").contentType(MediaType.APPLICATION_JSON)
                    .body(Map.of("username", b.username(), "password", b.password()))
                    .retrieve().body(Map.class);
            api = builder.clone().baseUrl(b.coreApiUrl())
                    .defaultHeader("Authorization", "Bearer " + token.get("accessToken")).build();
        }
        return api;
    }

    private static void register(RestClient api, VehicleFleet.Vehicle v) {
        LocalDate today = LocalDate.now(KST);
        ignoreConflict(() -> api.post().uri("/api/work-orders").contentType(MediaType.APPLICATION_JSON)
                .body(Map.of("woNo", v.woNo(), "vin", v.vin(), "model", v.model(), "planDate", today.toString()))
                .retrieve().toBodilessEntity());
        ignoreConflict(() -> api.post().uri("/api/tags").contentType(MediaType.APPLICATION_JSON)
                .body(Map.of("tagId", v.tagId(), "tagType", "UWB", "battery", 90))
                .retrieve().toBodilessEntity());
        ignoreConflict(() -> api.post().uri("/api/tags/{id}/map", v.tagId()).contentType(MediaType.APPLICATION_JSON)
                .body(Map.of("vin", v.vin()))
                .retrieve().toBodilessEntity());
    }

    private static void ignoreConflict(Runnable call) {
        try {
            call.run();
        } catch (HttpClientErrorException e) {
            if (e.getStatusCode() != HttpStatus.CONFLICT) {
                throw e;
            }
            log.debug("이미 존재: {}", e.getResponseBodyAsString());
        }
    }
}
