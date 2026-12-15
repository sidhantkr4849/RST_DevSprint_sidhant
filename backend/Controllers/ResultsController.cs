using System.Security.Claims;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Controllers;

[ApiController, Route("api/results"), Authorize]
public sealed class ResultsController(ExamSphereDbContext db) : ControllerBase
{
    [HttpGet("me"), Authorize(Roles = "STUDENT")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var results = await db.ExaminationResults.AsNoTracking().Where(r => r.Attempt!.StudentId == id && r.Attempt.Examination!.ResultsPublished)
            .OrderByDescending(r => r.FinalizedAtUtc).Select(r => new ResultResponse(r.AttemptId, r.Attempt!.ExaminationId, r.Attempt.Examination!.Title, r.MarksObtained, r.TotalMarks, r.Percentage, r.Passed, r.FinalizedAtUtc)).ToListAsync(ct);
        return Ok(results);
    }

    [HttpGet("examinations/{examinationId:guid}"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> ForExamination(Guid examinationId, CancellationToken ct)
    {
        if (!User.IsInRole("ADMINISTRATOR"))
        {
            var owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!await db.Examinations.AnyAsync(e => e.Id == examinationId && e.ExaminerId == owner, ct)) return Forbid();
        }
        var results = await db.ExaminationResults.AsNoTracking().Where(r => r.Attempt!.ExaminationId == examinationId)
            .OrderByDescending(r => r.FinalizedAtUtc).Select(r => new ResultResponse(r.AttemptId, r.Attempt!.ExaminationId, r.Attempt.Examination!.Title, r.MarksObtained, r.TotalMarks, r.Percentage, r.Passed, r.FinalizedAtUtc)).ToListAsync(ct);
        return Ok(results);
    }

    [HttpPut("examinations/{examinationId:guid}/publication"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Publish(Guid examinationId, [FromBody] bool publish, CancellationToken ct)
    {
        var exam = await db.Examinations.SingleOrDefaultAsync(e => e.Id == examinationId, ct);
        if (exam is null) return NotFound();
        if (!User.IsInRole("ADMINISTRATOR") && exam.ExaminerId != User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        if (publish && await db.ExaminationAttempts.AnyAsync(a => a.ExaminationId == examinationId && a.Status == Models.AttemptStatus.InProgress, ct))
            return Conflict(new { error = "Results cannot be published while attempts are still active." });
        exam.ResultsPublished = publish; await db.SaveChangesAsync(ct); return NoContent();
    }
}
