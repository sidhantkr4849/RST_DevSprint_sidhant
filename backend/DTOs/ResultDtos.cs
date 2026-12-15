using System.ComponentModel.DataAnnotations;
namespace ExamSphere.Api.DTOs;

public sealed record ResultResponse(Guid AttemptId, Guid ExaminationId, string ExaminationTitle, decimal MarksObtained, decimal TotalMarks,
    decimal Percentage, bool Passed, DateTimeOffset SubmittedAtUtc);
public sealed record RecordMonitoringEventRequest([Required, StringLength(40)] string EventType, [Range(1, long.MaxValue)] long Sequence,
    [StringLength(500)] string? Metadata);
public sealed record MonitoringEventResponse(Guid Id, Guid AttemptId, string StudentId, Guid ExaminationId, string EventType, long Sequence, DateTimeOffset OccurredAtUtc, string? Metadata);
