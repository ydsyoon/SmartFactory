package com.smartfactory.core.twin;

import com.smartfactory.core.tag.ZoneLocator;
import com.smartfactory.mes.MesService;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import java.net.URI;
import java.security.Principal;
import java.util.List;
import org.springframework.http.HttpStatus;
import org.springframework.http.ProblemDetail;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/twin")
public class TwinController {

    public static final String SCHEMA_VERSION = "twin/1";

    public record ZoneView(String zoneId, String processCode, double[][] polygon) {
    }

    public record EquipmentView(String equipId, String processCode, String status) {
    }

    public record ModelView(String schemaVersion, String deltaTopic, int ringSize, long headSeq, List<ZoneView> zones,
                            List<EquipmentView> equipments, List<TwinCommandService.KindView> commands) {
    }

    public record CommandRequest(@NotBlank @Size(max = 20) String equipId, @NotBlank @Size(max = 20) String command,
                                 @Size(max = 100) String reason) {
    }

    public record RejectRequest(@Size(max = 100) String reason) {
    }

    private final TwinHub hub;
    private final TwinCommandService commands;
    private final ZoneLocator zones;
    private final MesService mesService;

    public TwinController(TwinHub hub, TwinCommandService commands, ZoneLocator zones, MesService mesService) {
        this.hub = hub;
        this.commands = commands;
        this.zones = zones;
        this.mesService = mesService;
    }

    @GetMapping("/model")
    public ModelView model() {
        List<ZoneView> zoneViews = zones.all().stream()
                .map(z -> new ZoneView(z.zoneId(), z.processCode(), z.polygon())).toList();
        List<EquipmentView> equipments = mesService.equipments().stream()
                .map(e -> new EquipmentView(e.getEquipId(), e.getProcessCode(), e.getStatus())).toList();
        return new ModelView(SCHEMA_VERSION, TwinConfig.DELTA_TOPIC, hub.ringSize(), hub.headSeq(), zoneViews,
                equipments, TwinCommandService.catalog());
    }

    @GetMapping("/snapshot")
    public TwinHub.Snapshot snapshot() {
        return hub.snapshot();
    }

    @GetMapping("/delta")
    public TwinHub.DeltaPage delta(@RequestParam long from, @RequestParam(defaultValue = "1000") int limit) {
        return hub.deltas(from, limit);
    }

    @GetMapping("/commands")
    public List<TwinCommandService.CommandView> commands() {
        return commands.list();
    }

    @PostMapping("/commands")
    public TwinCommandService.CommandView request(@Valid @RequestBody CommandRequest req, Principal user,
                                                  HttpServletRequest http) {
        return commands.request(req.equipId(), req.command(), req.reason(), user.getName(), http.getRemoteAddr());
    }

    @PostMapping("/commands/{id}/approve")
    public TwinCommandService.CommandView approve(@PathVariable String id, Principal user, HttpServletRequest http) {
        return commands.approve(id, user.getName(), http.getRemoteAddr());
    }

    @PostMapping("/commands/{id}/reject")
    public TwinCommandService.CommandView reject(@PathVariable String id,
                                                 @Valid @RequestBody(required = false) RejectRequest req,
                                                 Principal user, HttpServletRequest http) {
        return commands.reject(id, user.getName(), req == null ? null : req.reason(), http.getRemoteAddr());
    }

    @ExceptionHandler(TwinHub.DeltaGoneException.class)
    public ProblemDetail gone(TwinHub.DeltaGoneException e) {
        ProblemDetail p = ProblemDetail.forStatusAndDetail(HttpStatus.GONE, e.getMessage());
        p.setType(URI.create("urn:smartfactory:twin:delta-gone"));
        p.setProperty("oldestSeq", e.oldestSeq());
        p.setProperty("headSeq", e.headSeq());
        return p;
    }
}
