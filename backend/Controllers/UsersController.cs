using ExamSphere.Api.DTOs;
using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Controllers;

[ApiController, Route("api/users"), Authorize(Roles = "ADMINISTRATOR")]
public sealed class UsersController(UserManager<ApplicationUser> users, ExamSphereDbContext db) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest request)
    {
        var role = request.Role.Trim().ToUpperInvariant();
        if (role is not ("ADMINISTRATOR" or "EXAMINER" or "STUDENT")) return BadRequest(new { error = "Role must be ADMINISTRATOR, EXAMINER, or STUDENT." });
        if (await users.FindByEmailAsync(request.Email) is not null) return Conflict(new { error = "Email is already in use." });
        var user = new ApplicationUser { UserName = request.Email.Trim(), Email = request.Email.Trim(), DisplayName = request.DisplayName.Trim(), EmailConfirmed = true };
        var created = await users.CreateAsync(user, request.TemporaryPassword);
        if (!created.Succeeded) return ValidationProblem(string.Join("; ", created.Errors.Select(e => e.Description)));
        var assigned = await users.AddToRoleAsync(user, role);
        if (!assigned.Succeeded)
        {
            await users.DeleteAsync(user);
            return Problem("Unable to assign requested role.", statusCode: 500);
        }
        return CreatedAtAction(nameof(Get), new { id = user.Id }, new UserResponse(user.Id, user.DisplayName, user.Email!, [role], user.IsActive));
    }

    [HttpGet]
    public async Task<ActionResult<object>> List([FromQuery] string? role, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Email!.Contains(search) || x.DisplayName.Contains(search));
        if (!string.IsNullOrWhiteSpace(role))
        {
            var normalizedRole = role.Trim().ToUpperInvariant();
            if (normalizedRole is not ("ADMINISTRATOR" or "EXAMINER" or "STUDENT")) return BadRequest(new { error = "Unknown role filter." });
            var roleUsers = await users.GetUsersInRoleAsync(normalizedRole);
            var ids = roleUsers.Select(x => x.Id).ToArray();
            query = query.Where(x => ids.Contains(x.Id));
        }
        var total = await query.CountAsync();
        var list = await query.OrderBy(x => x.Email).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var rows = new List<UserResponse>();
        foreach (var user in list)
        {
            var roles = await users.GetRolesAsync(user);
            rows.Add(new UserResponse(user.Id, user.DisplayName, user.Email!, roles.ToArray(), user.IsActive));
        }
        return Ok(new { page, pageSize, total, items = rows });
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserResponse>> Get(string id)
    {
        var user = await users.FindByIdAsync(id);
        return user is null ? NotFound() : Ok(new UserResponse(user.Id, user.DisplayName, user.Email!, (await users.GetRolesAsync(user)).ToArray(), user.IsActive));
    }

    [HttpPatch("{id}/active")]
    public async Task<IActionResult> SetActive(string id, [FromBody] bool active)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (user.Id == User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value && !active) return BadRequest(new { error = "Administrators cannot deactivate their own account." });
        user.IsActive = active;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        var result = await users.UpdateAsync(user);
        return result.Succeeded ? NoContent() : Problem("Unable to update account.", statusCode: 500);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, UpdateUserRequest request, CancellationToken ct)
    {
        var role = request.Role.Trim().ToUpperInvariant();
        if (role is not ("ADMINISTRATOR" or "EXAMINER" or "STUDENT")) return BadRequest(new { error = "Role must be ADMINISTRATOR, EXAMINER, or STUDENT." });
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (user.Id == User.FindFirstValue(ClaimTypes.NameIdentifier) && !(await users.IsInRoleAsync(user, role))) return BadRequest(new { error = "Administrators cannot change their own role." });
        var duplicate = await users.FindByEmailAsync(request.Email);
        if (duplicate is not null && duplicate.Id != user.Id) return Conflict(new { error = "Email is already in use." });

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        user.DisplayName = request.DisplayName.Trim();
        var emailResult = await users.SetEmailAsync(user, request.Email.Trim());
        if (!emailResult.Succeeded) return ValidationProblem(string.Join("; ", emailResult.Errors.Select(e => e.Description)));
        var nameResult = await users.SetUserNameAsync(user, request.Email.Trim());
        if (!nameResult.Succeeded) return ValidationProblem(string.Join("; ", nameResult.Errors.Select(e => e.Description)));
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        var updateResult = await users.UpdateAsync(user);
        if (!updateResult.Succeeded) return ValidationProblem(string.Join("; ", updateResult.Errors.Select(e => e.Description)));
        var oldRoles = await users.GetRolesAsync(user);
        if (!oldRoles.Contains(role))
        {
            var remove = await users.RemoveFromRolesAsync(user, oldRoles);
            if (!remove.Succeeded) return Problem("Unable to update role assignments.", statusCode: 500);
            var add = await users.AddToRoleAsync(user, role);
            if (!add.Succeeded) return Problem("Unable to assign requested role.", statusCode: 500);
        }
        await transaction.CommitAsync(ct);
        return Ok(new UserResponse(user.Id, user.DisplayName, user.Email!, [role], user.IsActive));
    }

    [HttpPost("{id}/password-reset")]
    public async Task<IActionResult> ResetPassword(string id, ResetPasswordRequest request)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        var resetToken = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, resetToken, request.NewPassword);
        return result.Succeeded ? NoContent() : ValidationProblem(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
