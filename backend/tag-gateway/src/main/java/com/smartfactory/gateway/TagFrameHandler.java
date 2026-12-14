package com.smartfactory.gateway;

import com.smartfactory.common.message.InspectionJudgedEvent;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.common.message.TagStatusEvent;
import com.smartfactory.common.protocol.TagFrame;
import io.micrometer.core.instrument.MeterRegistry;
import io.netty.buffer.ByteBuf;
import io.netty.buffer.ByteBufUtil;
import io.netty.channel.ChannelHandler;
import io.netty.channel.ChannelHandlerContext;
import io.netty.channel.SimpleChannelInboundHandler;
import io.netty.handler.codec.TooLongFrameException;
import io.netty.handler.timeout.IdleStateEvent;
import java.nio.charset.StandardCharsets;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Component;

/**
 * 프레임 1건 처리: 파싱 → 중복 필터 → MQ 발행 → ACK/NAK 응답.
 * MQ 발행(블로킹)을 위해 별도 EventExecutorGroup 에서 실행된다.
 */
@Component
@ChannelHandler.Sharable
public class TagFrameHandler extends SimpleChannelInboundHandler<ByteBuf> {

    private static final Logger log = LoggerFactory.getLogger(TagFrameHandler.class);
    /** 전문 원본 전용 로거 (logback-spring.xml 에서 별도 파일로 분리) */
    private static final Logger RAW = LoggerFactory.getLogger("RAW_FRAME");

    private final DuplicateFilter duplicateFilter;
    private final TagReadPublisher publisher;
    private final ReaderSessionRegistry sessions;
    private final MeterRegistry meterRegistry;

    public TagFrameHandler(DuplicateFilter duplicateFilter, TagReadPublisher publisher,
                           ReaderSessionRegistry sessions, MeterRegistry meterRegistry) {
        this.duplicateFilter = duplicateFilter;
        this.publisher = publisher;
        this.sessions = sessions;
        this.meterRegistry = meterRegistry;
    }

    @Override
    protected void channelRead0(ChannelHandlerContext ctx, ByteBuf msg) {
        String content = msg.toString(StandardCharsets.US_ASCII);
        RAW.info("{} {}", ctx.channel().remoteAddress(), ByteBufUtil.hexDump(msg));

        int stx = content.indexOf(TagFrame.STX);
        if (stx > 0) {
            log.warn("STX 이전 쓰레기 데이터 {}byte 폐기: {}", stx, ctx.channel().remoteAddress());
            content = content.substring(stx);
        }

        TagFrame.Parsed parsed;
        try {
            parsed = TagFrame.decode(content);
        } catch (IllegalArgumentException e) {
            log.warn("전문 형식 오류 ({}): {}", ctx.channel().remoteAddress(), e.getMessage());
            reply(ctx, TagFrame.NAK, "nak");
            return;
        }

        sessions.touch(ctx.channel().id().asShortText(), parsed.readerId(), ctx.channel().remoteAddress());
        if (parsed.isHeartbeat()) {
            reply(ctx, TagFrame.ACK, "heartbeat");
            return;
        }
        if (parsed.isJudgement()) {
            handleJudgement(ctx, parsed.judgement());
            return;
        }
        if (parsed.isTagStatus()) {
            handleTagStatus(ctx, parsed.tagStatus());
            return;
        }

        TagFrame.TagRead r = parsed.tagRead();
        if (duplicateFilter.isDuplicate(r.readerId(), r.tagId())) {
            reply(ctx, TagFrame.ACK, "duplicate");
            return;
        }
        try {
            publisher.publish(new TagReadEvent(r.readerId(), r.tagId(), r.rssi(), r.x(), r.y(), r.readAt()));
            duplicateFilter.markAccepted(r.readerId(), r.tagId());
            reply(ctx, TagFrame.ACK, "ok");
        } catch (RuntimeException e) {
            log.error("MQ 발행 실패 - 리더 재전송 요청(NAK): {}", e.getMessage());
            reply(ctx, TagFrame.NAK, "publish_error");
        }
    }

    /** 단말 판정은 작업자가 명시적으로 입력한 것이므로 중복 필터를 적용하지 않는다(core 에서 멱등 처리). */
    private void handleJudgement(ChannelHandlerContext ctx, TagFrame.Judgement j) {
        try {
            publisher.publishJudgement(new InspectionJudgedEvent(j.terminalId(), j.vin(), j.result(), j.defectCode(),
                    j.judgedAt()));
            log.info("단말 판정 수신 terminal={} vin={} result={} defect={}", j.terminalId(), j.vin(), j.result(),
                    j.defectCode());
            reply(ctx, TagFrame.ACK, "judge");
        } catch (RuntimeException e) {
            log.error("판정 MQ 발행 실패 - 단말 재전송 요청(NAK): {}", e.getMessage());
            reply(ctx, TagFrame.NAK, "publish_error");
        }
    }

    /** 센서 상태는 주기 텔레메트리(최신값 덮어쓰기)라 중복 필터를 적용하지 않는다. */
    private void handleTagStatus(ChannelHandlerContext ctx, TagFrame.TagStatus s) {
        try {
            publisher.publishStatus(new TagStatusEvent(s.readerId(), s.tagId(), s.battery(), s.temperature(),
                    s.measuredAt()));
            reply(ctx, TagFrame.ACK, "status");
        } catch (RuntimeException e) {
            log.error("센서상태 MQ 발행 실패 - 리더 재전송 요청(NAK): {}", e.getMessage());
            reply(ctx, TagFrame.NAK, "publish_error");
        }
    }

    @Override
    public void userEventTriggered(ChannelHandlerContext ctx, Object evt) throws Exception {
        if (evt instanceof IdleStateEvent) {
            log.warn("리더 무응답으로 연결 종료: {}", ctx.channel().remoteAddress());
            ctx.close();
            return;
        }
        super.userEventTriggered(ctx, evt);
    }

    @Override
    public void channelActive(ChannelHandlerContext ctx) throws Exception {
        log.info("리더 접속: {}", ctx.channel().remoteAddress());
        super.channelActive(ctx);
    }

    @Override
    public void channelInactive(ChannelHandlerContext ctx) throws Exception {
        log.info("리더 접속 해제: {}", ctx.channel().remoteAddress());
        sessions.remove(ctx.channel().id().asShortText());
        super.channelInactive(ctx);
    }

    @Override
    public void exceptionCaught(ChannelHandlerContext ctx, Throwable cause) {
        if (cause instanceof TooLongFrameException) {
            log.warn("프레임 길이 초과 ({}): {}", ctx.channel().remoteAddress(), cause.getMessage());
            reply(ctx, TagFrame.NAK, "nak");
            return;
        }
        log.error("채널 오류 - 연결 종료 ({})", ctx.channel().remoteAddress(), cause);
        ctx.close();
    }

    private void reply(ChannelHandlerContext ctx, byte code, String result) {
        meterRegistry.counter("sf.gateway.frames", "result", result).increment();
        ctx.writeAndFlush(ctx.alloc().buffer(1).writeByte(code));
    }
}
