package com.smartfactory.core.api;

import com.smartfactory.core.ops.AuditLogMapper;
import com.smartfactory.core.tag.Tag;
import com.smartfactory.core.tag.TagService;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import java.security.Principal;
import java.util.List;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/tags")
public class TagController {

    public record RegisterTagRequest(@NotBlank @Size(max = 16) String tagId, @NotNull Tag.Type tagType,
                                     @Min(0) @Max(100) Short battery) {
    }

    public record MapRequest(@NotBlank @Size(min = 17, max = 17) String vin) {
    }

    private final TagService tagService;
    private final AuditLogMapper audit;

    public TagController(TagService tagService, AuditLogMapper audit) {
        this.tagService = tagService;
        this.audit = audit;
    }

    @GetMapping
    public List<TagService.TagView> list() {
        return tagService.list();
    }

    @PostMapping
    @ResponseStatus(HttpStatus.CREATED)
    public void register(@Valid @RequestBody RegisterTagRequest req) {
        tagService.register(req.tagId(), req.tagType(), req.battery());
    }

    @PostMapping("/{tagId}/map")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void map(@PathVariable String tagId, @Valid @RequestBody MapRequest req, Principal user,
                    HttpServletRequest http) {
        tagService.map(tagId, req.vin());
        audit.insert(user.getName(), "TAG_MAP", tagId + "->" + req.vin(), http.getRemoteAddr());
    }

    @DeleteMapping("/{tagId}/map")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void unmap(@PathVariable String tagId, Principal user, HttpServletRequest http) {
        tagService.unmap(tagId);
        audit.insert(user.getName(), "TAG_UNMAP", tagId, http.getRemoteAddr());
    }
}
