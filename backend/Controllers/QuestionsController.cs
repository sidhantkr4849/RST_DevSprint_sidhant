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
}
