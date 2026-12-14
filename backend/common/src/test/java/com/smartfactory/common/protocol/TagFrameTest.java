package com.smartfactory.common.protocol;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.time.Instant;
import org.junit.jupiter.api.Test;

class TagFrameTest {

    @Test
    void tagReadRoundTrip() {
        var read = new TagFrame.TagRead("RD-01", "TAG0000000000001", -65,
                new BigDecimal("123.5"), new BigDecimal("7.25"), Instant.parse("2026-12-08T01:02:03Z"));

        byte[] frame = TagFrame.encodeTagRead(read);

        assertThat(frame).hasSize(TagFrame.MAX_FRAME_LEN);
        assertThat(frame[0]).isEqualTo(TagFrame.STX);
        assertThat(frame[frame.length - 1]).isEqualTo(TagFrame.ETX);
        String content = new String(frame, 0, frame.length - 1, StandardCharsets.US_ASCII);
        TagFrame.Parsed parsed = TagFrame.decode(content);
        assertThat(parsed.isHeartbeat()).isFalse();
        assertThat(parsed.tagRead().readerId()).isEqualTo("RD-01");
        assertThat(parsed.tagRead().tagId()).isEqualTo("TAG0000000000001");
        assertThat(parsed.tagRead().rssi()).isEqualTo(-65);
        assertThat(parsed.tagRead().x()).isEqualByComparingTo("123.50");
        assertThat(parsed.tagRead().y()).isEqualByComparingTo("7.25");
        assertThat(parsed.tagRead().readAt()).isEqualTo(read.readAt());
    }

    @Test
    void heartbeat() {
        byte[] frame = TagFrame.encodeHeartbeat("RD-02");
        TagFrame.Parsed parsed = TagFrame.decode(new String(frame, 0, frame.length - 1, StandardCharsets.US_ASCII));
        assertThat(parsed.isHeartbeat()).isTrue();
        assertThat(parsed.readerId()).isEqualTo("RD-02");
    }

    @Test
    void judgementRoundTrip() {
        var ng = new TagFrame.Judgement("PDA-01", "KMHXX00XXXX000001", "NG", "PNT01", Instant.parse("2026-12-08T01:02:03Z"));

        byte[] frame = TagFrame.encodeJudgement(ng);

        assertThat(frame.length).isLessThanOrEqualTo(TagFrame.MAX_FRAME_LEN);
        TagFrame.Parsed parsed = TagFrame.decode(new String(frame, 0, frame.length - 1, StandardCharsets.US_ASCII));
        assertThat(parsed.isJudgement()).isTrue();
        assertThat(parsed.readerId()).isEqualTo("PDA-01");
        assertThat(parsed.judgement()).isEqualTo(ng);

        var ok = new TagFrame.Judgement("PDA-01", "KMHXX00XXXX000001", "OK", null, ng.judgedAt());
        byte[] okFrame = TagFrame.encodeJudgement(ok);
        assertThat(TagFrame.decode(new String(okFrame, 0, okFrame.length - 1, StandardCharsets.US_ASCII)).judgement())
                .isEqualTo(ok);
    }

    @Test
    void rejectsInvalidJudgement() {
        String ts = "20261208100000";
        assertThatThrownBy(() -> TagFrame.decode("\u0002JD" + "PDA-01    " + "KMHXX00XXXX000001" + "XX" + "      " + ts))
                .hasMessageContaining("RESULT");
        assertThatThrownBy(() -> TagFrame.decode("\u0002JD" + "PDA-01    " + "KMHXX00XXXX000001" + "NG" + "      " + ts))
                .hasMessageContaining("DEFECT_CODE");
        assertThatThrownBy(() -> TagFrame.decode("\u0002JD" + "PDA-01    " + "SHORTVIN         " + "OK" + "      " + ts))
                .hasMessageContaining("VIN");
    }

    @Test
    void tagStatusRoundTrip() {
        var hot = new TagFrame.TagStatus("RD-01", "TAG0000000000001", 87, new BigDecimal("25.46"),
                Instant.parse("2026-12-08T01:02:03Z"));

        byte[] frame = TagFrame.encodeTagStatus(hot);

        assertThat(frame.length).isEqualTo(1 + 2 + TagFrame.TAG_STATUS_BODY_LEN + 1)
                .isLessThanOrEqualTo(TagFrame.MAX_FRAME_LEN);
        String content = new String(frame, 0, frame.length - 1, StandardCharsets.US_ASCII);
        assertThat(content).contains("087+25.5");
        TagFrame.Parsed parsed = TagFrame.decode(content);
        assertThat(parsed.isTagStatus()).isTrue();
        assertThat(parsed.readerId()).isEqualTo("RD-01");
        assertThat(parsed.tagStatus().battery()).isEqualTo(87);
        assertThat(parsed.tagStatus().temperature()).isEqualByComparingTo("25.5");
        assertThat(parsed.tagStatus().measuredAt()).isEqualTo(hot.measuredAt());

        var cold = new TagFrame.TagStatus("RD-01", "TAG0000000000001", 5, new BigDecimal("-5"), hot.measuredAt());
        byte[] coldFrame = TagFrame.encodeTagStatus(cold);
        assertThat(TagFrame.decode(new String(coldFrame, 0, coldFrame.length - 1, StandardCharsets.US_ASCII))
                .tagStatus().temperature()).isEqualByComparingTo("-5.0");
    }

    @Test
    void rejectsInvalidTagStatus() {
        String ts = "20261208100000";
        assertThatThrownBy(() -> TagFrame.decode("\u0002TS" + "RD-01     " + "TAG0000000000001" + "101" + "+25.0" + ts))
                .hasMessageContaining("BATTERY");
        assertThatThrownBy(() -> TagFrame.decode("\u0002TS" + "RD-01     " + "TAG0000000000001" + "080" + "+2X.0" + ts))
                .hasMessageContaining("형식");
        assertThatThrownBy(() -> TagFrame.encodeTagStatus(new TagFrame.TagStatus("RD-01", "T1", 50,
                new BigDecimal("150"), Instant.now()))).hasMessageContaining("온도");
    }

    @Test
    void rejectsMalformedFrames() {
        assertThatThrownBy(() -> TagFrame.decode("TR0000")).hasMessageContaining("STX");
        assertThatThrownBy(() -> TagFrame.decode("\u0002XX")).hasMessageContaining("TYPE");
        assertThatThrownBy(() -> TagFrame.decode("\u0002TRshort")).hasMessageContaining("길이");
        String badNumber = "\u0002TR" + "RD-01     " + "TAG0000000000001" + "-0AB" + "00001.00" + "00001.00" + "20261208100000";
        assertThatThrownBy(() -> TagFrame.decode(badNumber)).hasMessageContaining("형식");
    }
}
