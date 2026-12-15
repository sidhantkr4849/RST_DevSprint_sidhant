namespace ExamSphere.Api.Models;

public sealed class Examination
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public string ExaminerId { get; set; } = string.Empty;
    public ApplicationUser? Examiner { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal PassingMarks { get; set; }
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset EndsAtUtc { get; set; }
    public int? DurationMinutes { get; set; }
    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<ExaminationQuestion> Questions { get; set; } = [];
    public List<ExaminationAssignment> Assignments { get; set; } = [];
}

public sealed class ExaminationQuestion
{
    public Guid ExaminationId { get; set; }
    public Examination? Examination { get; set; }
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public int Position { get; set; }
    public decimal Marks { get; set; }
}

public sealed class ExaminationAssignment
{
    public Guid ExaminationId { get; set; }
    public Examination? Examination { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser? Student { get; set; }
}
