using System.ComponentModel.DataAnnotations;
namespace ExamSphere.Api.DTOs;

public sealed record CreateExaminationRequest([Required, StringLength(180, MinimumLength = 3)] string Title,
    [StringLength(3000)] string Description, [StringLength(5000)] string Instructions, Guid SubjectId,
    [Required, MinLength(1)] Guid[] QuestionIds, [Required] string[] StudentIds, decimal PassingMarks,
    DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc, int? DurationMinutes);
public sealed record ExaminationSummary(Guid Id, string Title, string Description, string Instructions, Guid SubjectId,
    string ExaminerId, decimal TotalMarks, decimal PassingMarks, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc,
    int? DurationMinutes, bool IsPublished, string Availability);
public sealed record SaveAnswerRequest(int? SelectedOption);
public sealed record AttemptQuestion(Guid Id, int Position, string Text, string OptionA, string OptionB, string OptionC, string OptionD, int? SelectedOption);
public sealed record AttemptResponse(Guid Id, Guid ExaminationId, string Status, DateTimeOffset StartedAtUtc,
    DateTimeOffset EffectiveDeadlineUtc, DateTimeOffset ServerTimeUtc, DateTimeOffset? SubmittedAtUtc, IReadOnlyList<AttemptQuestion> Questions);
