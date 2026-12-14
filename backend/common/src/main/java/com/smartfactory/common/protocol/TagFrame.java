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
 * JD(작업자 단말 검사판정) BODY : TERMINAL_ID(10) | VIN(17) | RESULT(2, OK/NG) | DEFECT_CODE(6, OK 면 공백) | TIMESTAMP(14)
 * TS(태그 센서상태) BODY : READER_ID(10) | TAG_ID(16) | BATTERY(3, 000~100 %) | TEMP(5, 부호+소수1자리 예 +25.5) | TIMESTAMP(14)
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
    public static final String TYPE_JUDGE = "JD";
    public static final String TYPE_TAG_STATUS = "TS";

    public static final String RESULT_OK = "OK";
    public static final String RESULT_NG = "NG";

    public static final int READER_ID_LEN = 10;
    public static final int TAG_ID_LEN = 16;
    public static final int RSSI_LEN = 4;
    public static final int COORD_LEN = 8;
    public static final int TIMESTAMP_LEN = 14;
    public static final int TERMINAL_ID_LEN = 10;
    public static final int VIN_LEN = 17;
    public static final int RESULT_LEN = 2;
    public static final int DEFECT_CODE_LEN = 6;
    public static final int JUDGE_BODY_LEN = TERMINAL_ID_LEN + VIN_LEN + RESULT_LEN + DEFECT_CODE_LEN + TIMESTAMP_LEN;
    public static final int BATTERY_LEN = 3;
    public static final int TEMP_LEN = 5;
    public static final int TAG_STATUS_BODY_LEN = READER_ID_LEN + TAG_ID_LEN + BATTERY_LEN + TEMP_LEN + TIMESTAMP_LEN;
    public static final int TAG_READ_BODY_LEN = READER_ID_LEN + TAG_ID_LEN + RSSI_LEN + COORD_LEN * 2 + TIMESTAMP_LEN;
    public static final int MAX_FRAME_LEN = 1 + 2 + TAG_READ_BODY_LEN + 1;

    public static final ZoneId ZONE = ZoneId.of("Asia/Seoul");
    private static final DateTimeFormatter TS = DateTimeFormatter.ofPattern("yyyyMMddHHmmss");

    private TagFrame() {
    }

    /** 파싱된 프레임. readerId 는 리더/단말 ID. TR 이면 tagRead, JD 이면 judgement, TS 이면 tagStatus 만 채워진다. */
    public record Parsed(String type, String readerId, TagRead tagRead, Judgement judgement, TagStatus tagStatus) {
        public Parsed(String type, String readerId, TagRead tagRead) {
            this(type, readerId, tagRead, null, null);
        }

        public Parsed(String type, String readerId, TagRead tagRead, Judgement judgement) {
            this(type, readerId, tagRead, judgement, null);
        }

        public boolean isHeartbeat() {
            return TYPE_HEARTBEAT.equals(type);
        }

        public boolean isJudgement() {
            return TYPE_JUDGE.equals(type);
        }

        public boolean isTagStatus() {
            return TYPE_TAG_STATUS.equals(type);
        }
    }

    /** 태그 센서 상태(배터리 %, 온도 ℃). 태그가 주기적으로 송신하는 텔레메트리. */
    public record TagStatus(String readerId, String tagId, int battery, BigDecimal temperature, Instant measuredAt) {
    }

    /** 작업자 단말(PDA) 검사 판정. defectCode 는 OK 면 null. */
    public record Judgement(String terminalId, String vin, String result, String defectCode, Instant judgedAt) {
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

    public static byte[] encodeJudgement(Judgement j) {
        String body = pad(j.terminalId(), TERMINAL_ID_LEN)
                + pad(j.vin(), VIN_LEN)
                + pad(j.result(), RESULT_LEN)
                + pad(j.defectCode() == null ? "" : j.defectCode(), DEFECT_CODE_LEN)
                + TS.format(LocalDateTime.ofInstant(j.judgedAt(), ZONE));
        return frame(TYPE_JUDGE + body);
    }

    public static byte[] encodeTagStatus(TagStatus s) {
        if (s.battery() < 0 || s.battery() > 100) {
            throw new IllegalArgumentException("배터리 범위(0~100) 초과: " + s.battery());
        }
        String temp = String.format(Locale.ROOT, "%+05.1f", s.temperature().setScale(1, RoundingMode.HALF_UP));
        if (temp.length() != TEMP_LEN) {
            throw new IllegalArgumentException("온도 범위 초과: " + s.temperature());
        }
        String body = pad(s.readerId(), READER_ID_LEN)
                + pad(s.tagId(), TAG_ID_LEN)
                + String.format(Locale.ROOT, "%03d", s.battery())
                + temp
                + TS.format(LocalDateTime.ofInstant(s.measuredAt(), ZONE));
        return frame(TYPE_TAG_STATUS + body);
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
            case TYPE_JUDGE -> {
                requireLength(body, JUDGE_BODY_LEN);
                Judgement j = parseJudgement(body);
                yield new Parsed(type, j.terminalId(), null, j);
            }
            case TYPE_TAG_STATUS -> {
                requireLength(body, TAG_STATUS_BODY_LEN);
                TagStatus s = parseTagStatus(body);
                yield new Parsed(type, s.readerId(), null, null, s);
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

    private static TagStatus parseTagStatus(String body) {
        int p = 0;
        String readerId = body.substring(p, p += READER_ID_LEN).trim();
        String tagId = body.substring(p, p += TAG_ID_LEN).trim();
        String battery = body.substring(p, p += BATTERY_LEN);
        String temp = body.substring(p, p += TEMP_LEN);
        String ts = body.substring(p, p + TIMESTAMP_LEN);
        if (readerId.isEmpty() || tagId.isEmpty()) {
            throw new IllegalArgumentException("READER_ID/TAG_ID 공백");
        }
        try {
            int b = Integer.parseInt(battery);
            if (b < 0 || b > 100) {
                throw new IllegalArgumentException("BATTERY 범위 오류: " + b);
            }
            Instant at = LocalDateTime.parse(ts, TS).atZone(ZONE).toInstant();
            return new TagStatus(readerId, tagId, b, new BigDecimal(temp.trim()), at);
        } catch (NumberFormatException | DateTimeParseException e) {
            throw new IllegalArgumentException("숫자/일시 형식 오류: " + e.getMessage(), e);
        }
    }

    private static Judgement parseJudgement(String body) {
        int p = 0;
        String terminalId = body.substring(p, p += TERMINAL_ID_LEN).trim();
        String vin = body.substring(p, p += VIN_LEN).trim();
        String result = body.substring(p, p += RESULT_LEN);
        String defectCode = body.substring(p, p += DEFECT_CODE_LEN).trim();
        String ts = body.substring(p, p + TIMESTAMP_LEN);
        if (terminalId.isEmpty() || vin.length() != VIN_LEN) {
            throw new IllegalArgumentException("TERMINAL_ID/VIN 형식 오류");
        }
        if (!RESULT_OK.equals(result) && !RESULT_NG.equals(result)) {
            throw new IllegalArgumentException("RESULT 형식 오류: " + result);
        }
        if (RESULT_NG.equals(result) && defectCode.isEmpty()) {
            throw new IllegalArgumentException("NG 판정에 DEFECT_CODE 누락");
        }
        try {
            Instant judgedAt = LocalDateTime.parse(ts, TS).atZone(ZONE).toInstant();
            return new Judgement(terminalId, vin, result, defectCode.isEmpty() ? null : defectCode, judgedAt);
        } catch (DateTimeParseException e) {
            throw new IllegalArgumentException("일시 형식 오류: " + e.getMessage(), e);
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
