using System.Security.Claims;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ExamSphere.Api.Controllers;

[ApiController, Route("api"), Authorize]
public sealed class MonitoringController(ExamSphereDbContext db) : ControllerBase
{
    [HttpPost("attempts/{attemptId:guid}/monitoring"), Authorize(Roles = "STUDENT")]
    public async Task<IActionResult> Record(Guid attemptId, RecordMonitoringEventRequest request, CancellationToken ct)
    {
        var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var attempt = await db.ExaminationAttempts.SingleOrDefaultAsync(a => a.Id == attemptId && a.StudentId == studentId, ct);
        if (attempt is null) return NotFound();
        if (attempt.Status != ExamSphere.Api.Models.AttemptStatus.InProgress || attempt.EffectiveDeadlineUtc <= DateTimeOffset.UtcNow) return Conflict(new { error = "Monitoring events are accepted only during an active attempt." });
        var allowed = new[] { "visibility_hidden", "visibility_visible", "window_blur", "window_focus", "fullscreen_exit", "copy", "paste", "context_menu" };
        if (!allowed.Contains(request.EventType, StringComparer.Ordinal)) return BadRequest(new { error = "Unsupported monitoring event type." });
        var duplicate = await db.MonitoringEvents.AnyAsync(e => e.AttemptId == attemptId && e.Sequence == request.Sequence, ct);
        if (!duplicate)
        {
            db.MonitoringEvents.Add(new MonitoringEvent { AttemptId = attemptId, EventType = request.EventType, Sequence = request.Sequence, OccurredAtUtc = DateTimeOffset.UtcNow, Metadata = request.Metadata });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { /* Duplicate sequence: idempotent retry. */ }
        }
        return NoContent();
    }

    [HttpGet("examinations/{examinationId:guid}/monitoring"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> List(Guid examinationId, CancellationToken ct)
    {
        if (!User.IsInRole("ADMINISTRATOR") && !await db.Examinations.AnyAsync(e => e.Id == examinationId && e.ExaminerId == User.FindFirstValue(ClaimTypes.NameIdentifier), ct)) return Forbid();
        var events = await db.MonitoringEvents.AsNoTracking().Where(e => e.Attempt!.ExaminationId == examinationId)
            .OrderBy(e => e.AttemptId).ThenBy(e => e.Sequence).Select(e => new MonitoringEventResponse(e.Id, e.AttemptId, e.Attempt!.StudentId, e.Attempt.ExaminationId, e.EventType, e.Sequence, e.OccurredAtUtc, e.Metadata)).ToListAsync(ct);
        return Ok(events);
    }
}
