package com.smartfactory.common.protocol;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.nio.charset.StandardCharsets;
import java.time.Instant;
import java.time.LocalDateTime;
import java.time.ZoneId;
import java.time.format.DateTimeFormatter;
import java.time.format.DateTimeParseException;
import java.util.Locale;

/**
 * 리더 ↔ tag-gateway Socket 전문 코덱 (ASCII).
 *
 * <pre>
 * 프레임 : STX(0x02) | TYPE(2) | BODY | ETX(0x03)
 * TR(태그인식) BODY : READER_ID(10) | TAG_ID(16) | RSSI(4) | X(8) | Y(8) | TIMESTAMP(14, yyyyMMddHHmmss KST)
 * HB(하트비트) BODY : READER_ID(10)
 * 응답 : ACK(0x06) / NAK(0x15) 1byte
 * </pre>
 */
public final class TagFrame {

    public static final byte STX = 0x02;
    public static final byte ETX = 0x03;
    public static final byte ACK = 0x06;
    public static final byte NAK = 0x15;

    public static final String TYPE_TAG_READ = "TR";
    public static final String TYPE_HEARTBEAT = "HB";

    public static final int READER_ID_LEN = 10;
    public static final int TAG_ID_LEN = 16;
    public static final int RSSI_LEN = 4;
    public static final int COORD_LEN = 8;
    public static final int TIMESTAMP_LEN = 14;
    public static final int TAG_READ_BODY_LEN = READER_ID_LEN + TAG_ID_LEN + RSSI_LEN + COORD_LEN * 2 + TIMESTAMP_LEN;
    public static final int MAX_FRAME_LEN = 1 + 2 + TAG_READ_BODY_LEN + 1;

    public static final ZoneId ZONE = ZoneId.of("Asia/Seoul");
    private static final DateTimeFormatter TS = DateTimeFormatter.ofPattern("yyyyMMddHHmmss");

    private TagFrame() {
    }

    /** 파싱된 프레임. 하트비트면 tagRead 가 null. */
    public record Parsed(String type, String readerId, TagRead tagRead) {
        public boolean isHeartbeat() {
            return TYPE_HEARTBEAT.equals(type);
        }
    }

    public record TagRead(String readerId, String tagId, int rssi, BigDecimal x, BigDecimal y, Instant readAt) {
    }

    public static byte[] encodeTagRead(TagRead r) {
        String body = pad(r.readerId(), READER_ID_LEN)
                + pad(r.tagId(), TAG_ID_LEN)
                + String.format(Locale.ROOT, "%04d", r.rssi())
                + coord(r.x())
                + coord(r.y())
                + TS.format(LocalDateTime.ofInstant(r.readAt(), ZONE));
        return frame(TYPE_TAG_READ + body);
    }

    public static byte[] encodeHeartbeat(String readerId) {
        return frame(TYPE_HEARTBEAT + pad(readerId, READER_ID_LEN));
    }

    /**
     * STX~ETX 사이 내용(ETX 제외, STX 포함)을 파싱한다.
     *
     * @throws IllegalArgumentException 형식 오류
     */
    public static Parsed decode(String content) {
        if (content.isEmpty() || content.charAt(0) != STX) {
            throw new IllegalArgumentException("STX 누락");
        }
        if (content.length() < 3) {
            throw new IllegalArgumentException("TYPE 누락");
        }
        String type = content.substring(1, 3);
        String body = content.substring(3);
        return switch (type) {
            case TYPE_HEARTBEAT -> {
                requireLength(body, READER_ID_LEN);
                yield new Parsed(type, body.trim(), null);
            }
            case TYPE_TAG_READ -> {
                requireLength(body, TAG_READ_BODY_LEN);
                yield new Parsed(type, body.substring(0, READER_ID_LEN).trim(), parseTagRead(body));
            }
            default -> throw new IllegalArgumentException("알 수 없는 TYPE: " + type);
        };
    }

    private static TagRead parseTagRead(String body) {
        int p = 0;
        String readerId = body.substring(p, p += READER_ID_LEN).trim();
        String tagId = body.substring(p, p += TAG_ID_LEN).trim();
        String rssi = body.substring(p, p += RSSI_LEN);
        String x = body.substring(p, p += COORD_LEN);
        String y = body.substring(p, p += COORD_LEN);
        String ts = body.substring(p, p + TIMESTAMP_LEN);
        if (readerId.isEmpty() || tagId.isEmpty()) {
            throw new IllegalArgumentException("READER_ID/TAG_ID 공백");
        }
        try {
            Instant readAt = LocalDateTime.parse(ts, TS).atZone(ZONE).toInstant();
            return new TagRead(readerId, tagId, Integer.parseInt(rssi.trim()),
                    new BigDecimal(x.trim()), new BigDecimal(y.trim()), readAt);
        } catch (NumberFormatException | DateTimeParseException e) {
            throw new IllegalArgumentException("숫자/일시 형식 오류: " + e.getMessage(), e);
        }
    }

    private static void requireLength(String body, int expected) {
        if (body.length() != expected) {
            throw new IllegalArgumentException("BODY 길이 오류: expected=" + expected + ", actual=" + body.length());
        }
    }

    private static String coord(BigDecimal v) {
        String s = String.format(Locale.ROOT, "%08.2f", v.setScale(2, RoundingMode.HALF_UP));
        if (s.length() != COORD_LEN) {
            throw new IllegalArgumentException("좌표 범위 초과: " + v);
        }
        return s;
    }

    private static String pad(String v, int len) {
        if (v.length() > len) {
            throw new IllegalArgumentException("길이 초과(" + len + "): " + v);
        }
        return String.format(Locale.ROOT, "%-" + len + "s", v);
    }

    private static byte[] frame(String payload) {
        byte[] p = payload.getBytes(StandardCharsets.US_ASCII);
        byte[] out = new byte[p.length + 2];
        out[0] = STX;
        System.arraycopy(p, 0, out, 1, p.length);
        out[out.length - 1] = ETX;
        return out;
    }
}
