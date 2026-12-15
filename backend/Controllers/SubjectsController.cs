using System.Security.Claims;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Controllers;

[ApiController, Route("api/subjects")]
public sealed class SubjectsController(ExamSphereDbContext db) : ControllerBase
{
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.Subjects.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Name.Contains(search));
        var count = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Name).Skip((page - 1) * pageSize).Take(pageSize).Select(x => new { x.Id, x.Name, x.Description }).ToListAsync(ct);
        return Ok(new { page, pageSize, total = count, items });
    }

    [HttpPost, Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Create(CreateSubjectRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await db.Subjects.AnyAsync(x => x.Name.ToLower() == name.ToLower(), ct)) return Conflict(new { error = "A subject with that name already exists." });
        var item = new Subject { Name = name, Description = request.Description?.Trim(), CreatedById = User.FindFirstValue(ClaimTypes.NameIdentifier)! };
        db.Subjects.Add(item); await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), new { id = item.Id }, new { item.Id, item.Name, item.Description });
    }

    [HttpPut("{id:guid}"), Authorize(Roles = "ADMINISTRATOR,EXAMINER")]
    public async Task<IActionResult> Rename(Guid id, CreateSubjectRequest request, CancellationToken ct)
    {
        var item = await db.Subjects.FindAsync([id], ct);
        if (item is null) return NotFound();
        var isAdmin = User.IsInRole("ADMINISTRATOR");
        if (!isAdmin && item.CreatedById != User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        var name = request.Name.Trim();
        if (await db.Subjects.AnyAsync(x => x.Id != id && x.Name.ToLower() == name.ToLower(), ct)) return Conflict(new { error = "A subject with that name already exists." });
        item.Name = name; item.Description = request.Description?.Trim(); await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}"), Authorize(Roles = "ADMINISTRATOR")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var item = await db.Subjects.FindAsync([id], ct);
        if (item is null) return NotFound();
        if (await db.Questions.AnyAsync(x => x.SubjectId == id, ct) || await db.Examinations.AnyAsync(x => x.SubjectId == id, ct)) return Conflict(new { error = "Subject is referenced by questions or examinations." });
        db.Subjects.Remove(item); await db.SaveChangesAsync(ct); return NoContent();
    }
}
