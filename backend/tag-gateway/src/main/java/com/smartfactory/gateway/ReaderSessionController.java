package com.smartfactory.gateway;

import java.util.List;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/readers")
public class ReaderSessionController {

    private final ReaderSessionRegistry sessions;

    public ReaderSessionController(ReaderSessionRegistry sessions) {
        this.sessions = sessions;
    }

    @GetMapping("/sessions")
    public List<ReaderSessionRegistry.Session> sessions() {
        return sessions.list();
    }
}
