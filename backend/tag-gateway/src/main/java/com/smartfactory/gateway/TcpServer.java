package com.smartfactory.gateway;

import com.smartfactory.common.protocol.TagFrame;
import io.netty.bootstrap.ServerBootstrap;
import io.netty.buffer.Unpooled;
import io.netty.channel.Channel;
import io.netty.channel.ChannelInitializer;
import io.netty.channel.ChannelOption;
import io.netty.channel.EventLoopGroup;
import io.netty.channel.MultiThreadIoEventLoopGroup;
import io.netty.channel.nio.NioIoHandler;
import io.netty.channel.socket.SocketChannel;
import io.netty.channel.socket.nio.NioServerSocketChannel;
import io.netty.handler.codec.DelimiterBasedFrameDecoder;
import io.netty.handler.timeout.IdleStateHandler;
import io.netty.util.concurrent.DefaultEventExecutorGroup;
import io.netty.util.concurrent.EventExecutorGroup;
import java.util.concurrent.TimeUnit;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.health.contributor.Health;
import org.springframework.boot.health.contributor.HealthIndicator;
import org.springframework.context.SmartLifecycle;
import org.springframework.stereotype.Component;

/** 리더 접속용 Netty TCP 서버. 프레임은 ETX 구분자로 분리한다. */
@Component("tcpServer")
public class TcpServer implements SmartLifecycle, HealthIndicator {

    private static final Logger log = LoggerFactory.getLogger(TcpServer.class);

    private final GatewayProperties props;
    private final TagFrameHandler handler;
    private final ReaderSessionRegistry sessions;

    private EventLoopGroup boss;
    private EventLoopGroup workers;
    private EventExecutorGroup businessGroup;
    private volatile Channel serverChannel;

    public TcpServer(GatewayProperties props, TagFrameHandler handler, ReaderSessionRegistry sessions) {
        this.props = props;
        this.handler = handler;
        this.sessions = sessions;
    }

    @Override
    public void start() {
        boss = new MultiThreadIoEventLoopGroup(1, NioIoHandler.newFactory());
        workers = new MultiThreadIoEventLoopGroup(NioIoHandler.newFactory());
        businessGroup = new DefaultEventExecutorGroup(props.workerThreads());
        try {
            serverChannel = new ServerBootstrap()
                    .group(boss, workers)
                    .channel(NioServerSocketChannel.class)
                    .option(ChannelOption.SO_BACKLOG, 128)
                    .childOption(ChannelOption.SO_KEEPALIVE, true)
                    .childOption(ChannelOption.TCP_NODELAY, true)
                    .childHandler(new ChannelInitializer<SocketChannel>() {
                        @Override
                        protected void initChannel(SocketChannel ch) {
                            ch.pipeline()
                                    .addLast(new IdleStateHandler(props.idleTimeoutSeconds(), 0, 0, TimeUnit.SECONDS))
                                    .addLast(new DelimiterBasedFrameDecoder(TagFrame.MAX_FRAME_LEN,
                                            Unpooled.wrappedBuffer(new byte[] {TagFrame.ETX})))
                                    .addLast(businessGroup, handler);
                        }
                    })
                    .bind(props.tcpPort()).sync().channel();
            log.info("Tag gateway TCP 서버 시작: port={}", props.tcpPort());
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            throw new IllegalStateException("TCP 서버 시작 중단", e);
        }
    }

    @Override
    public void stop() {
        if (serverChannel != null) {
            serverChannel.close().syncUninterruptibly();
            serverChannel = null;
        }
        if (boss != null) {
            boss.shutdownGracefully().syncUninterruptibly();
            workers.shutdownGracefully().syncUninterruptibly();
            businessGroup.shutdownGracefully().syncUninterruptibly();
        }
        log.info("Tag gateway TCP 서버 종료");
    }

    @Override
    public boolean isRunning() {
        return serverChannel != null && serverChannel.isActive();
    }

    /** 실제 바인딩 포트 (tcp-port=0 테스트용) */
    public int boundPort() {
        return ((java.net.InetSocketAddress) serverChannel.localAddress()).getPort();
    }

    @Override
    public Health health() {
        if (!isRunning()) {
            return Health.down().withDetail("tcpPort", props.tcpPort()).build();
        }
        return Health.up()
                .withDetail("tcpPort", boundPort())
                .withDetail("connectedReaders", sessions.list().size())
                .build();
    }
}
