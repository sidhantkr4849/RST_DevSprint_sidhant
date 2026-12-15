using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController, Route("api/questions")]
public sealed class QuestionsController(IQuestionService questions) : ControllerBase
{
    [HttpGet, Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Search([FromQuery] Guid? subjectId, [FromQuery] Difficulty? difficulty, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var creatorId = User.IsInRole("ADMINISTRATOR") ? null : User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Ok(new { page, pageSize, items = await questions.SearchAsync(subjectId, difficulty, search, creatorId, page, pageSize, true, ct) });
    }

    [HttpGet("{id:guid}"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var creatorId = User.IsInRole("ADMINISTRATOR") ? null : User.FindFirstValue(ClaimTypes.NameIdentifier);
        var q = await questions.GetAsync(id, creatorId, true, ct); return q is null ? NotFound() : Ok(q);
    }

    [HttpPost, Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Create(CreateQuestionRequest request, CancellationToken ct)
    {
        var options = new[] { request.OptionA, request.OptionB, request.OptionC, request.OptionD }.Select(x => x.Trim()).ToArray();
        if (!Enum.IsDefined(request.Difficulty)) return BadRequest(new { error = "Difficulty must be Easy, Medium, or Hard." });
        if (options.Any(string.IsNullOrWhiteSpace) || options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 4)
            return BadRequest(new { error = "Exactly four nonempty, distinct options are required." });
        try
        {
            var q = await questions.CreateAsync(request, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
            return CreatedAtAction(nameof(Get), new { id = q.Id }, q);
        }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPut("{id:guid}"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Update(Guid id, CreateQuestionRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.Difficulty)) return BadRequest(new { error = "Difficulty must be Easy, Medium, or Hard." });
        var options = new[] { request.OptionA, request.OptionB, request.OptionC, request.OptionD }.Select(x => x.Trim()).ToArray();
        if (options.Any(string.IsNullOrWhiteSpace) || options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 4) return BadRequest(new { error = "Exactly four nonempty, distinct options are required." });
        try
        {
            var creatorId = User.IsInRole("ADMINISTRATOR") ? null : User.FindFirstValue(ClaimTypes.NameIdentifier);
            var item = await questions.UpdateAsync(id, request, creatorId, ct);
            return item is null ? NotFound() : Ok(item);
        }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpDelete("{id:guid}"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        try
        {
            var creatorId = User.IsInRole("ADMINISTRATOR") ? null : User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await questions.DeleteAsync(id, creatorId, ct);
            return result is null ? NotFound() : NoContent();
        }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }
}
