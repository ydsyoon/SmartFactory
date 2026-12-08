package com.smartfactory.core.api;

import com.smartfactory.core.tag.LocationService;
import java.time.Duration;
import java.time.Instant;
import java.util.List;
import java.util.NoSuchElementException;
import org.springframework.format.annotation.DateTimeFormat;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/vehicles")
public class VehicleController {

    private static final Duration MAX_RANGE = Duration.ofDays(7);

    private final LocationService locationService;

    public VehicleController(LocationService locationService) {
        this.locationService = locationService;
    }

    @GetMapping("/{vin}/location")
    public LocationService.VehicleLocation location(@PathVariable String vin) {
        return locationService.vehicleLocation(vin).orElseThrow(() -> new NoSuchElementException("차량 없음: " + vin));
    }

    /** 위치 이력 조회 (기본: 최근 1시간, 최대 7일) */
    @GetMapping("/{vin}/history")
    public List<LocationService.LocationMessage> history(
            @PathVariable String vin,
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE_TIME) Instant from,
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE_TIME) Instant to) {
        Instant end = to == null ? Instant.now() : to;
        Instant start = from == null ? end.minus(Duration.ofHours(1)) : from;
        if (!start.isBefore(end) || Duration.between(start, end).compareTo(MAX_RANGE) > 0) {
            throw new IllegalArgumentException("조회 기간은 from < to, 최대 7일입니다.");
        }
        return locationService.history(vin, start, end);
    }
}
