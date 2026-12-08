package com.smartfactory.simulator;

import com.smartfactory.common.protocol.TagFrame;
import io.netty.bootstrap.Bootstrap;
import io.netty.buffer.ByteBuf;
import io.netty.buffer.Unpooled;
import io.netty.channel.Channel;
import io.netty.channel.ChannelHandlerContext;
import io.netty.channel.ChannelInitializer;
import io.netty.channel.ChannelOption;
import io.netty.channel.EventLoopGroup;
import io.netty.channel.MultiThreadIoEventLoopGroup;
import io.netty.channel.SimpleChannelInboundHandler;
import io.netty.channel.nio.NioIoHandler;
import io.netty.channel.socket.SocketChannel;
import io.netty.channel.socket.nio.NioSocketChannel;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicLong;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

/** 리더 1대 = TCP 연결 1개. 연결이 끊기면 3초 후 재접속. */
public class ReaderClient {

    private static final Logger log = LoggerFactory.getLogger(ReaderClient.class);

    final String readerId;
    final AtomicLong acks = new AtomicLong();
    final AtomicLong naks = new AtomicLong();
    private final Bootstrap bootstrap;
    private volatile Channel channel;
    private volatile boolean stopped;

    public ReaderClient(String readerId, String host, int port, EventLoopGroup group) {
        this.readerId = readerId;
        this.bootstrap = new Bootstrap().group(group).channel(NioSocketChannel.class)
                .option(ChannelOption.CONNECT_TIMEOUT_MILLIS, 3000)
                .option(ChannelOption.TCP_NODELAY, true)
                .remoteAddress(host, port)
                .handler(new ChannelInitializer<SocketChannel>() {
                    @Override
                    protected void initChannel(SocketChannel ch) {
                        ch.pipeline().addLast(new SimpleChannelInboundHandler<ByteBuf>() {
                            @Override
                            protected void channelRead0(ChannelHandlerContext ctx, ByteBuf msg) {
                                while (msg.isReadable()) {
                                    byte b = msg.readByte();
                                    if (b == TagFrame.ACK) {
                                        acks.incrementAndGet();
                                    } else if (b == TagFrame.NAK) {
                                        naks.incrementAndGet();
                                    }
                                }
                            }

                            @Override
                            public void channelInactive(ChannelHandlerContext ctx) {
                                log.warn("[{}] 연결 종료", readerId);
                                scheduleReconnect(ctx.channel().eventLoop());
                            }

                            @Override
                            public void exceptionCaught(ChannelHandlerContext ctx, Throwable cause) {
                                log.warn("[{}] 오류: {}", readerId, cause.getMessage());
                                ctx.close();
                            }
                        });
                    }
                });
    }

    public static EventLoopGroup newGroup() {
        return new MultiThreadIoEventLoopGroup(1, NioIoHandler.newFactory());
    }

    public void connect() {
        if (stopped) {
            return;
        }
        bootstrap.connect().addListener(f -> {
            if (f.isSuccess()) {
                channel = ((io.netty.channel.ChannelFuture) f).channel();
                log.info("[{}] 게이트웨이 연결", readerId);
            } else {
                log.warn("[{}] 연결 실패: {}", readerId, f.cause().getMessage());
                scheduleReconnect(bootstrap.config().group().next());
            }
        });
    }

    private void scheduleReconnect(io.netty.util.concurrent.EventExecutor executor) {
        if (!stopped) {
            executor.schedule(this::connect, 3, TimeUnit.SECONDS);
        }
    }

    public boolean send(byte[] frame) {
        Channel ch = channel;
        if (ch == null || !ch.isActive()) {
            return false;
        }
        ch.writeAndFlush(Unpooled.wrappedBuffer(frame));
        return true;
    }

    public void stop() {
        stopped = true;
        Channel ch = channel;
        if (ch != null) {
            ch.close();
        }
    }
}
