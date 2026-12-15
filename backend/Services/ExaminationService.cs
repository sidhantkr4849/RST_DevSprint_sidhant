using System.Data;
using System.Security.Claims;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class ExaminationService(ExamSphereDbContext db, UserManager<ApplicationUser> users)
{
    public async Task<ExaminationSummary> CreateAsync(CreateExaminationRequest request, string userId, bool administrator, CancellationToken ct)
    {
        var start = request.StartsAtUtc.ToUniversalTime(); var end = request.EndsAtUtc.ToUniversalTime();
        if (start >= end) throw new ArgumentException("Start time must precede end time.");
        if (request.DurationMinutes is <= 0) throw new ArgumentException("Duration must be positive when supplied.");
        if (request.DurationMinutes > (end - start).TotalMinutes) throw new ArgumentException("Duration cannot exceed the scheduled window.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.Subjects.AnyAsync(s => s.Id == request.SubjectId, ct)) throw new ArgumentException("Subject does not exist.");
        var questionQuery = db.Questions.AsQueryable();
        if (!administrator) questionQuery = questionQuery.Where(q => q.CreatedById == userId);
        var questions = await questionQuery.Where(q => request.QuestionIds.Contains(q.Id)).ToListAsync(ct);
        if (questions.Count != request.QuestionIds.Distinct().Count()) throw new ArgumentException("Question IDs must exist and be unique.");
        if (questions.Any(q => q.SubjectId != request.SubjectId)) throw new ArgumentException("All questions must belong to the selected subject.");
        var total = questions.Sum(q => q.Marks);
        if (request.PassingMarks < 0 || request.PassingMarks > total) throw new ArgumentException("Passing marks must be between zero and the total marks.");
        var students = await users.Users.Where(u => request.StudentIds.Contains(u.Id) && u.IsActive).ToListAsync(ct);
        if (students.Count != request.StudentIds.Distinct().Count()) throw new ArgumentException("Every assigned student must exist, be active, and appear once.");
        foreach (var student in students)
            if (!await users.IsInRoleAsync(student, "STUDENT")) throw new ArgumentException("Only student accounts can be assigned.");
        var exam = new Examination { Title = request.Title.Trim(), Description = request.Description.Trim(), Instructions = request.Instructions.Trim(), SubjectId = request.SubjectId, ExaminerId = userId, TotalMarks = total, PassingMarks = request.PassingMarks, StartsAtUtc = start, EndsAtUtc = end, DurationMinutes = request.DurationMinutes };
        exam.Questions = questions.Select((q, i) => new ExaminationQuestion { ExaminationId = exam.Id, QuestionId = q.Id, Position = i + 1, Marks = q.Marks }).ToList();
        exam.Assignments = students.Select(s => new ExaminationAssignment { ExaminationId = exam.Id, StudentId = s.Id }).ToList();
        db.Examinations.Add(exam); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Map(exam, DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<ExaminationSummary>> ListAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var query = db.Examinations.AsNoTracking();
        if (user.IsInRole("STUDENT"))
        {
            var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
            query = query.Where(e => e.IsPublished && e.Assignments.Any(a => a.StudentId == id));
        }
        else if (user.IsInRole("EXAMINER"))
        {
            var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
            query = query.Where(e => e.ExaminerId == id);
        }
        var now = DateTimeOffset.UtcNow;
        var exams = await query.OrderBy(e => e.StartsAtUtc).ToListAsync(ct);
        return exams.Select(e => Map(e, now)).ToArray();
    }

    public async Task<bool> PublishAsync(Guid id, string userId, bool administrator, bool publish, CancellationToken ct)
    {
        var exam = await db.Examinations.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (exam is null) return false;
        if (!administrator && exam.ExaminerId != userId) throw new UnauthorizedAccessException();
        if (await db.ExaminationAttempts.AnyAsync(a => a.ExaminationId == id && a.Status != AttemptStatus.InProgress, ct)) throw new InvalidOperationException("A finalized examination cannot be unpublished or edited.");
        exam.IsPublished = publish; await db.SaveChangesAsync(ct); return true;
    }

    private static ExaminationSummary Map(Examination e, DateTimeOffset now)
    {
        var status = !e.IsPublished ? "Unpublished" : now < e.StartsAtUtc ? "Upcoming" : now < e.EndsAtUtc ? "Available" : "Completed";
        return new(e.Id, e.Title, e.Description, e.Instructions, e.SubjectId, e.ExaminerId, e.TotalMarks, e.PassingMarks, e.StartsAtUtc, e.EndsAtUtc, e.DurationMinutes, e.IsPublished, status);
    }
}
