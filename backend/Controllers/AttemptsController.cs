using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController, Route("api"), Authorize(Roles = "STUDENT")]
public sealed class AttemptsController(AttemptService attempts) : ControllerBase
{
    [HttpGet("attempts/mine")]
    public async Task<IActionResult> Mine(CancellationToken ct) => Ok(await attempts.ListMineAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct));

    [HttpPost("examinations/{examinationId:guid}/attempts")]
    public async Task<IActionResult> Start(Guid examinationId, CancellationToken ct)
    {
        try { return Ok(await attempts.StartAsync(examinationId, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct)); }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpGet("attempts/{id:guid}")]
    public async Task<IActionResult> Resume(Guid id, CancellationToken ct)
    {
        try { return Ok(await attempts.GetAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct)); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpPut("attempts/{id:guid}/answers/{questionId:guid}")]
    public async Task<IActionResult> Save(Guid id, Guid questionId, SaveAnswerRequest request, CancellationToken ct)
    {
        try { await attempts.SaveAnswerAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier)!, questionId, request.SelectedOption, ct); return NoContent(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpPost("attempts/{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        try { await attempts.SubmitAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct); return NoContent(); }
        catch (KeyNotFoundException) { return NotFound(); }
    }
}
