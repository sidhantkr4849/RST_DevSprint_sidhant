using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public interface IQuestionService
{
    Task<QuestionResponse?> GetAsync(Guid id, string? creatorId, bool includeAnswer, CancellationToken ct);
    Task<IReadOnlyList<QuestionResponse>> SearchAsync(Guid? subjectId, Difficulty? difficulty, string? search, string? creatorId, int page, int pageSize, bool includeAnswer, CancellationToken ct);
    Task<QuestionResponse> CreateAsync(CreateQuestionRequest request, string creatorId, CancellationToken ct);
    Task<QuestionResponse?> UpdateAsync(Guid id, CreateQuestionRequest request, string? creatorId, CancellationToken ct);
    Task<bool?> DeleteAsync(Guid id, string? creatorId, CancellationToken ct);
}

public sealed class QuestionService(ExamSphereDbContext db) : IQuestionService
{
    public async Task<QuestionResponse?> GetAsync(Guid id, string? creatorId, bool includeAnswer, CancellationToken ct)
    {
        var q = await db.Questions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (creatorId == null || x.CreatedById == creatorId), ct);
        return q is null ? null : Map(q, includeAnswer);
    }

    public async Task<IReadOnlyList<QuestionResponse>> SearchAsync(Guid? subjectId, Difficulty? difficulty, string? search, string? creatorId, int page, int pageSize, bool includeAnswer, CancellationToken ct)
    {
        var query = db.Questions.AsNoTracking();
        if (subjectId.HasValue) query = query.Where(x => x.SubjectId == subjectId.Value);
        if (difficulty.HasValue) query = query.Where(x => x.Difficulty == difficulty.Value);
        if (creatorId is not null) query = query.Where(x => x.CreatedById == creatorId);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Text.Contains(search));
        var rows = await query.OrderBy(x => x.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return rows.Select(q => Map(q, includeAnswer)).ToArray();
    }

    public async Task<QuestionResponse> CreateAsync(CreateQuestionRequest request, string creatorId, CancellationToken ct)
    {
        if (!await db.Subjects.AnyAsync(x => x.Id == request.SubjectId, ct)) throw new ArgumentException("Subject does not exist.");
        var q = new Question { SubjectId = request.SubjectId, Text = request.Text.Trim(), OptionA = request.OptionA.Trim(), OptionB = request.OptionB.Trim(), OptionC = request.OptionC.Trim(), OptionD = request.OptionD.Trim(), CorrectOption = request.CorrectOption, Difficulty = request.Difficulty, Marks = request.Marks, CreatedById = creatorId };
        db.Questions.Add(q);
        await db.SaveChangesAsync(ct);
        return Map(q, true);
    }

    public async Task<QuestionResponse?> UpdateAsync(Guid id, CreateQuestionRequest request, string? creatorId, CancellationToken ct)
    {
        var q = await db.Questions.SingleOrDefaultAsync(x => x.Id == id && (creatorId == null || x.CreatedById == creatorId), ct);
        if (q is null) return null;
        if (await db.ExaminationQuestions.AnyAsync(x => x.QuestionId == id, ct)) throw new InvalidOperationException("A question used by an examination cannot be changed.");
        if (!await db.Subjects.AnyAsync(x => x.Id == request.SubjectId, ct)) throw new ArgumentException("Subject does not exist.");
        q.SubjectId = request.SubjectId; q.Text = request.Text.Trim(); q.OptionA = request.OptionA.Trim(); q.OptionB = request.OptionB.Trim();
        q.OptionC = request.OptionC.Trim(); q.OptionD = request.OptionD.Trim(); q.CorrectOption = request.CorrectOption;
        q.Difficulty = request.Difficulty; q.Marks = request.Marks; q.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct); return Map(q, true);
    }

    public async Task<bool?> DeleteAsync(Guid id, string? creatorId, CancellationToken ct)
    {
        var q = await db.Questions.SingleOrDefaultAsync(x => x.Id == id && (creatorId == null || x.CreatedById == creatorId), ct);
        if (q is null) return null;
        if (await db.ExaminationQuestions.AnyAsync(x => x.QuestionId == id, ct)) throw new InvalidOperationException("A question used by an examination cannot be deleted.");
        db.Questions.Remove(q); await db.SaveChangesAsync(ct); return true;
    }

    private static QuestionResponse Map(Question q, bool includeAnswer) => new(q.Id, q.SubjectId, q.Text, q.OptionA, q.OptionB, q.OptionC, q.OptionD, includeAnswer ? q.CorrectOption : null, q.Difficulty, q.Marks, q.CreatedById, q.CreatedAtUtc);
}
