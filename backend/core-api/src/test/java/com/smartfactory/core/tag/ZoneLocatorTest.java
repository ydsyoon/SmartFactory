package com.smartfactory.core.tag;

import static org.assertj.core.api.Assertions.assertThat;

import org.junit.jupiter.api.Test;

class ZoneLocatorTest {

    final ZoneLocator.Zone body = new ZoneLocator.Zone("Z-BODY", "BODY",
            new double[][] {{0, 0}, {100, 0}, {100, 50}, {0, 50}});

    final ZoneLocator.Zone triangle = new ZoneLocator.Zone("Z-T", "T", new double[][] {{0, 0}, {10, 0}, {0, 10}});

    @Test
    void pointInsideRectangle() {
        assertThat(body.contains(50, 25)).isTrue();
        assertThat(body.contains(0.1, 49.9)).isTrue();
    }

    @Test
    void pointOutsideRectangle() {
        assertThat(body.contains(150, 25)).isFalse();
        assertThat(body.contains(50, 60)).isFalse();
        assertThat(body.contains(-1, 25)).isFalse();
    }

    @Test
    void concaveSideOfTriangle() {
        assertThat(triangle.contains(2, 2)).isTrue();
        assertThat(triangle.contains(8, 8)).isFalse();
    }
}
