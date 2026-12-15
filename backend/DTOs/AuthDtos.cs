using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.DTOs;

public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAtUtc, string DisplayName, string[] Roles);
public sealed record CreateUserRequest([Required, StringLength(120)] string DisplayName, [Required, EmailAddress] string Email, [Required, MinLength(12)] string TemporaryPassword, [Required] string Role);
public sealed record UpdateUserRequest([Required, StringLength(120)] string DisplayName, [Required, EmailAddress] string Email, [Required] string Role);
public sealed record ResetPasswordRequest([Required, MinLength(12)] string NewPassword);
public sealed record UserResponse(string Id, string DisplayName, string Email, string[] Roles, bool IsActive);
public sealed record CreateQuestionRequest(Guid SubjectId, [Required, StringLength(2000, MinimumLength = 5)] string Text,
    [Required] string OptionA, [Required] string OptionB, [Required] string OptionC, [Required] string OptionD,
    [Range(1, 4)] int CorrectOption, Models.Difficulty Difficulty, [Range(typeof(decimal), "0.01", "10000")] decimal Marks);
public sealed record QuestionResponse(Guid Id, Guid SubjectId, string Text, string OptionA, string OptionB, string OptionC, string OptionD, int? CorrectOption, Models.Difficulty Difficulty, decimal Marks, string CreatedById, DateTimeOffset CreatedAtUtc);
public sealed record CreateSubjectRequest([Required, StringLength(120, MinimumLength = 2)] string Name, [StringLength(1000)] string? Description);
