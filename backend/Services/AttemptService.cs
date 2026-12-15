using System.Data;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ExamSphere.Api.Services;

public sealed class AttemptService(ExamSphereDbContext db)
{
    public async Task<IReadOnlyList<AttemptResponse>> ListMineAsync(string studentId, CancellationToken ct)
    {
        var ids = await db.ExaminationAttempts.AsNoTracking().Where(a => a.StudentId == studentId && a.Status == AttemptStatus.InProgress).Select(a => a.Id).ToListAsync(ct);
        var items = new List<AttemptResponse>();
        foreach (var id in ids) items.Add(await GetAsync(id, studentId, ct));
        return items;
    }

    public async Task<AttemptResponse> StartAsync(Guid examinationId, string studentId, CancellationToken ct)
    {
        var exam = await db.Examinations.Include(e => e.Assignments).Include(e => e.Questions).ThenInclude(q => q.Question)
            .SingleOrDefaultAsync(e => e.Id == examinationId, ct) ?? throw new KeyNotFoundException("Examination not found.");
        var now = DateTimeOffset.UtcNow;
        if (!exam.IsPublished || !exam.Assignments.Any(a => a.StudentId == studentId)) throw new UnauthorizedAccessException();
        if (now < exam.StartsAtUtc) throw new InvalidOperationException("The examination has not started yet.");
        if (now >= exam.EndsAtUtc) throw new InvalidOperationException("The scheduled examination window has ended.");
        var existing = await db.ExaminationAttempts.Include(a => a.Answers).SingleOrDefaultAsync(a => a.ExaminationId == examinationId && a.StudentId == studentId, ct);
        if (existing is not null)
        {
            if (existing.Status == AttemptStatus.InProgress && existing.EffectiveDeadlineUtc <= now) await FinalizeAsync(existing.Id, auto: true, ct);
            if (existing.Status != AttemptStatus.InProgress) throw new InvalidOperationException("An attempt has already been finalized.");
            return await GetAsync(existing.Id, studentId, ct);
        }
        var deadline = exam.DurationMinutes is int minutes ? Min(exam.EndsAtUtc, now.AddMinutes(minutes)) : exam.EndsAtUtc;
        var attempt = new ExaminationAttempt { ExaminationId = exam.Id, StudentId = studentId, StartedAtUtc = now, EffectiveDeadlineUtc = deadline };
        db.ExaminationAttempts.Add(attempt);
        foreach (var item in exam.Questions) attempt.Answers.Add(new StudentAnswer { AttemptId = attempt.Id, QuestionId = item.QuestionId });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(attempt).State = EntityState.Detached;
            var concurrent = await db.ExaminationAttempts.AsNoTracking().SingleOrDefaultAsync(a => a.ExaminationId == examinationId && a.StudentId == studentId, ct);
            if (concurrent is { Status: AttemptStatus.InProgress }) return await GetAsync(concurrent.Id, studentId, ct);
            throw new InvalidOperationException("An attempt has already been finalized.", ex);
        }
        return await GetAsync(attempt.Id, studentId, ct);
    }

    public async Task<AttemptResponse> GetAsync(Guid id, string studentId, CancellationToken ct)
    {
        var attempt = await LoadAsync(id, studentId, ct) ?? throw new KeyNotFoundException("Attempt not found.");
        if (attempt.Status == AttemptStatus.InProgress && attempt.EffectiveDeadlineUtc <= DateTimeOffset.UtcNow) await FinalizeAsync(id, auto: true, ct);
        attempt = await LoadAsync(id, studentId, ct) ?? throw new KeyNotFoundException("Attempt not found.");
        var questions = attempt.Examination!.Questions.OrderBy(q => q.Position).Select(q => new AttemptQuestion(q.QuestionId, q.Position, q.Question!.Text, q.Question.OptionA, q.Question.OptionB, q.Question.OptionC, q.Question.OptionD, attempt.Answers.SingleOrDefault(a => a.QuestionId == q.QuestionId)?.SelectedOption)).ToArray();
        return new(attempt.Id, attempt.ExaminationId, attempt.Status.ToString(), attempt.StartedAtUtc, attempt.EffectiveDeadlineUtc, DateTimeOffset.UtcNow, attempt.SubmittedAtUtc, questions);
    }

    public async Task SaveAnswerAsync(Guid id, string studentId, Guid questionId, int? selectedOption, CancellationToken ct)
    {
        if (selectedOption is < 1 or > 4) throw new ArgumentException("Selected option must be between 1 and 4 or null.");
        var attempt = await LoadAsync(id, studentId, ct) ?? throw new KeyNotFoundException("Attempt not found.");
        if (attempt.Status != AttemptStatus.InProgress) throw new InvalidOperationException("The attempt is finalized.");
        if (DateTimeOffset.UtcNow >= attempt.EffectiveDeadlineUtc) { await FinalizeAsync(id, auto: true, ct); throw new InvalidOperationException("The attempt deadline has passed."); }
        if (!attempt.Examination!.Questions.Any(q => q.QuestionId == questionId)) throw new ArgumentException("Question is not part of this examination.");
        var answer = await db.StudentAnswers.SingleAsync(a => a.AttemptId == id && a.QuestionId == questionId, ct);
        answer.SelectedOption = selectedOption; answer.UpdatedAtUtc = DateTimeOffset.UtcNow; await db.SaveChangesAsync(ct);
    }

    public Task SubmitAsync(Guid id, string studentId, CancellationToken ct) => FinalizeOwnedAsync(id, studentId, ct);

    public async Task FinalizeExpiredAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var ids = await db.ExaminationAttempts.AsNoTracking().Where(a => a.Status == AttemptStatus.InProgress && a.EffectiveDeadlineUtc <= now).Select(a => a.Id).Take(200).ToListAsync(ct);
        foreach (var id in ids) await FinalizeAsync(id, auto: true, ct);
    }

    private async Task FinalizeOwnedAsync(Guid id, string studentId, CancellationToken ct)
    {
        var attempt = await LoadAsync(id, studentId, ct) ?? throw new KeyNotFoundException("Attempt not found.");
        await FinalizeAsync(id, auto: DateTimeOffset.UtcNow >= attempt.EffectiveDeadlineUtc, ct);
    }

    private async Task FinalizeAsync(Guid id, bool auto, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var attempt = await db.ExaminationAttempts.Include(a => a.Examination).ThenInclude(e => e!.Questions).ThenInclude(q => q.Question).Include(a => a.Answers)
            .SingleOrDefaultAsync(a => a.Id == id, ct);
        if (attempt is null || attempt.Status != AttemptStatus.InProgress)
        {
            if (attempt is not null) db.Entry(attempt).State = EntityState.Detached;
            await tx.RollbackAsync(ct); return;
        }
        var now = DateTimeOffset.UtcNow;
        if (!auto && now >= attempt.EffectiveDeadlineUtc) auto = true;
        if (now < attempt.EffectiveDeadlineUtc && auto) { await tx.RollbackAsync(ct); return; }
        var marks = attempt.Examination!.Questions.Sum(q => q.Marks * (attempt.Answers.SingleOrDefault(a => a.QuestionId == q.QuestionId)?.SelectedOption == q.Question!.CorrectOption ? 1 : 0));
        var total = attempt.Examination.TotalMarks;
        var passed = marks >= attempt.Examination.PassingMarks;
        var changed = await db.ExaminationAttempts.Where(a => a.Id == id && a.Status == AttemptStatus.InProgress)
            .ExecuteUpdateAsync(setters => setters.SetProperty(a => a.Status, auto ? AttemptStatus.AutoSubmitted : AttemptStatus.Submitted)
                .SetProperty(a => a.SubmittedAtUtc, now).SetProperty(a => a.Score, marks).SetProperty(a => a.Passed, passed), ct);
        if (changed == 1)
        {
            db.ExaminationResults.Add(new ExaminationResult { AttemptId = id, MarksObtained = marks, TotalMarks = total, Percentage = total == 0 ? 0 : Math.Round(marks * 100 / total, 2), Passed = passed, FinalizedAtUtc = now });
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        db.Entry(attempt).State = EntityState.Detached;
    }

    private Task<ExaminationAttempt?> LoadAsync(Guid id, string studentId, CancellationToken ct) => db.ExaminationAttempts.Include(a => a.Answers).Include(a => a.Examination).ThenInclude(e => e!.Questions).ThenInclude(q => q.Question).SingleOrDefaultAsync(a => a.Id == id && a.StudentId == studentId, ct);
    private static DateTimeOffset Min(DateTimeOffset x, DateTimeOffset y) => x <= y ? x : y;
}

public sealed class DeadlineWorker(IServiceScopeFactory scopes, ILogger<DeadlineWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { using var scope = scopes.CreateScope(); await scope.ServiceProvider.GetRequiredService<AttemptService>().FinalizeExpiredAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Deadline processing failed; it will retry on the next interval."); }
        }
    }
}
