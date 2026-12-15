using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController, Route("api/examinations"), Authorize]
public sealed class ExaminationsController(ExaminationService examinations) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await examinations.ListAsync(User, ct));

    [HttpPost, Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Create(CreateExaminationRequest request, CancellationToken ct)
    {
        try
        {
            var item = await examinations.CreateAsync(request, User.FindFirstValue(ClaimTypes.NameIdentifier)!, User.IsInRole("ADMINISTRATOR"), ct);
            return CreatedAtAction(nameof(List), new { id = item.Id }, item);
        }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPut("{id:guid}/publication"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> SetPublished(Guid id, [FromBody] bool publish, CancellationToken ct)
    {
        try
        {
            var result = await examinations.PublishAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier)!, User.IsInRole("ADMINISTRATOR"), publish, ct);
            return result ? NoContent() : NotFound();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }
}
