package com.smartfactory.gateway;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.argThat;
import static org.mockito.Mockito.doThrow;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;

import com.smartfactory.common.message.InspectionJudgedEvent;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.common.message.TagStatusEvent;
import com.smartfactory.common.protocol.TagFrame;
import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import io.netty.buffer.ByteBuf;
import io.netty.buffer.Unpooled;
import io.netty.channel.embedded.EmbeddedChannel;
import io.netty.handler.codec.DelimiterBasedFrameDecoder;
import java.math.BigDecimal;
import java.time.Instant;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.amqp.AmqpException;

class TagFrameHandlerTest {

    TagReadPublisher publisher;
    EmbeddedChannel channel;

    @BeforeEach
    void setUp() {
        publisher = mock(TagReadPublisher.class);
        var props = new GatewayProperties(0, 3, 1.5, 30, 1);
        var handler = new TagFrameHandler(new DuplicateFilter(props), publisher,
                new ReaderSessionRegistry(), new SimpleMeterRegistry());
        channel = new EmbeddedChannel(
                new DelimiterBasedFrameDecoder(TagFrame.MAX_FRAME_LEN, Unpooled.wrappedBuffer(new byte[] {TagFrame.ETX})),
                handler);
    }

    @Test
    void publishesValidFrameAndAcks() {
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001")));

        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        verify(publisher).publish(any(TagReadEvent.class));
    }

    @Test
    void splitAndMergedTcpSegmentsAreReassembled() {
        byte[] a = frame("TAG0000000000001");
        byte[] b = frame("TAG0000000000002");
        byte[] merged = new byte[a.length + b.length];
        System.arraycopy(a, 0, merged, 0, a.length);
        System.arraycopy(b, 0, merged, a.length, b.length);

        channel.writeInbound(Unpooled.wrappedBuffer(merged, 0, 20));
        channel.writeInbound(Unpooled.wrappedBuffer(merged, 20, merged.length - 20));

        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        verify(publisher, times(2)).publish(any(TagReadEvent.class));
    }

    @Test
    void duplicateWithinWindowIsAckedButNotPublished() {
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001")));
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001")));

        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        verify(publisher, times(1)).publish(any(TagReadEvent.class));
    }

    @Test
    void movedTagWithinWindowIsPublishedButJitterIsNot() {
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001", "10.00", "5.00")));
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001", "10.40", "5.60")));
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001", "20.00", "5.00")));
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001", "21.00", "5.00")));

        for (int i = 0; i < 4; i++) {
            assertThat(readReply()).isEqualTo(TagFrame.ACK);
        }
        verify(publisher, times(2)).publish(any(TagReadEvent.class));
        verify(publisher).publish(argThat((TagReadEvent e) -> e.x().compareTo(new BigDecimal("20.00")) == 0));
    }

    @Test
    void malformedFrameIsNaked() {
        channel.writeInbound(Unpooled.wrappedBuffer(new byte[] {TagFrame.STX, 'T', 'R', '1', TagFrame.ETX}));

        assertThat(readReply()).isEqualTo(TagFrame.NAK);
    }

    @Test
    void publishFailureIsNakedAndRetransmissionIsNotTreatedAsDuplicate() {
        doThrow(new AmqpException("down")).doNothing().when(publisher).publish(any());

        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001")));
        channel.writeInbound(Unpooled.wrappedBuffer(frame("TAG0000000000001")));

        assertThat(readReply()).isEqualTo(TagFrame.NAK);
        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        verify(publisher, times(2)).publish(any(TagReadEvent.class));
    }

    @Test
    void judgementIsPublishedWithoutDuplicateFilter() {
        byte[] jd = TagFrame.encodeJudgement(
                new TagFrame.Judgement("PDA-01", "KMHXX00XXXX000001", "NG", "PNT01", Instant.now()));

        channel.writeInbound(Unpooled.wrappedBuffer(jd));
        channel.writeInbound(Unpooled.wrappedBuffer(jd));

        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        verify(publisher, times(2)).publishJudgement(argThat((InspectionJudgedEvent e) ->
                e.vin().equals("KMHXX00XXXX000001") && e.result().equals("NG") && e.defectCode().equals("PNT01")));
        verify(publisher, times(0)).publish(any());
    }

    @Test
    void judgementPublishFailureIsNaked() {
        doThrow(new AmqpException("down")).when(publisher).publishJudgement(any());

        channel.writeInbound(Unpooled.wrappedBuffer(TagFrame.encodeJudgement(
                new TagFrame.Judgement("PDA-01", "KMHXX00XXXX000001", "OK", null, Instant.now()))));

        assertThat(readReply()).isEqualTo(TagFrame.NAK);
    }

    @Test
    void tagStatusIsPublishedWithoutDuplicateFilter() {
        byte[] ts = TagFrame.encodeTagStatus(new TagFrame.TagStatus("RD-01", "TAG0000000000001", 42,
                new BigDecimal("31.5"), Instant.now()));

        channel.writeInbound(Unpooled.wrappedBuffer(ts));
        channel.writeInbound(Unpooled.wrappedBuffer(ts));

        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        assertThat(readReply()).isEqualTo(TagFrame.ACK);
        verify(publisher, times(2)).publishStatus(argThat((TagStatusEvent e) ->
                e.tagId().equals("TAG0000000000001") && e.battery() == 42
                        && e.temperature().compareTo(new BigDecimal("31.5")) == 0));
        verify(publisher, times(0)).publish(any());
    }

    @Test
    void tagStatusPublishFailureIsNaked() {
        doThrow(new AmqpException("down")).when(publisher).publishStatus(any());

        channel.writeInbound(Unpooled.wrappedBuffer(TagFrame.encodeTagStatus(new TagFrame.TagStatus("RD-01",
                "TAG0000000000001", 42, new BigDecimal("31.5"), Instant.now()))));

        assertThat(readReply()).isEqualTo(TagFrame.NAK);
    }

    @Test
    void heartbeatIsAcked() {
        channel.writeInbound(Unpooled.wrappedBuffer(TagFrame.encodeHeartbeat("RD-01")));

        assertThat(readReply()).isEqualTo(TagFrame.ACK);
    }

    private byte readReply() {
        ByteBuf out = channel.readOutbound();
        assertThat(out).as("응답 없음").isNotNull();
        try {
            return out.readByte();
        } finally {
            out.release();
        }
    }

    private static byte[] frame(String tagId) {
        return frame(tagId, "10.00", "5.00");
    }

    private static byte[] frame(String tagId, String x, String y) {
        return TagFrame.encodeTagRead(new TagFrame.TagRead("RD-01", tagId, -60,
                new BigDecimal(x), new BigDecimal(y), Instant.now()));
    }
}
