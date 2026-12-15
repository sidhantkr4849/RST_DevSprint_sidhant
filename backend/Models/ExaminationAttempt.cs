namespace ExamSphere.Api.Models;

public enum AttemptStatus { InProgress, Submitted, AutoSubmitted, Expired }

public sealed class ExaminationAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExaminationId { get; set; }
    public Examination? Examination { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser? Student { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset EffectiveDeadlineUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public decimal? Score { get; set; }
    public bool? Passed { get; set; }
    public List<StudentAnswer> Answers { get; set; } = [];
}

public sealed class StudentAnswer
{
    public Guid AttemptId { get; set; }
    public ExaminationAttempt? Attempt { get; set; }
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public int? SelectedOption { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ExaminationResult
{
    public Guid AttemptId { get; set; }
    public ExaminationAttempt? Attempt { get; set; }
    public decimal MarksObtained { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal Percentage { get; set; }
    public bool Passed { get; set; }
    public DateTimeOffset FinalizedAtUtc { get; set; }
}

public sealed class MonitoringEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public ExaminationAttempt? Attempt { get; set; }
    public string EventType { get; set; } = string.Empty;
    public long Sequence { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string? Metadata { get; set; }
}
