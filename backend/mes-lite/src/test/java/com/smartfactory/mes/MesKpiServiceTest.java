package com.smartfactory.mes;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.List;
import org.junit.jupiter.api.Test;

class MesKpiServiceTest {

    @Test
    void percentileUsesNearestRank() {
        List<Double> values = List.of(1.0, 2.0, 3.0, 4.0, 5.0, 6.0, 7.0, 8.0, 9.0, 10.0,
                11.0, 12.0, 13.0, 14.0, 15.0, 16.0, 17.0, 18.0, 19.0, 100.0);
        assertThat(MesKpiService.percentile(values, 0.95)).isEqualTo(19.0);
        assertThat(MesKpiService.percentile(List.of(42.0), 0.95)).isEqualTo(42.0);
        assertThat(MesKpiService.percentile(List.of(), 0.95)).isZero();
    }
}
