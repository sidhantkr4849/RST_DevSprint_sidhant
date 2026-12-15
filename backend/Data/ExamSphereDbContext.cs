using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

public sealed class ExamSphereDbContext(DbContextOptions<ExamSphereDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExaminationQuestion> ExaminationQuestions => Set<ExaminationQuestion>();
    public DbSet<ExaminationAssignment> ExaminationAssignments => Set<ExaminationAssignment>();
    public DbSet<ExaminationAttempt> ExaminationAttempts => Set<ExaminationAttempt>();
    public DbSet<StudentAnswer> StudentAnswers => Set<StudentAnswer>();
    public DbSet<ExaminationResult> ExaminationResults => Set<ExaminationResult>();
    public DbSet<MonitoringEvent> MonitoringEvents => Set<MonitoringEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Subject>().HasIndex(x => x.Name).IsUnique();
        modelBuilder.Entity<Question>().Property(x => x.Marks).HasPrecision(8, 2);
        modelBuilder.Entity<Question>().HasIndex(x => new { x.SubjectId, x.Difficulty });
        modelBuilder.Entity<Question>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Questions_CorrectOption", "\"CorrectOption\" BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_Questions_Marks_Positive", "\"Marks\" > 0");
        });
        modelBuilder.Entity<Examination>().Property(x => x.TotalMarks).HasPrecision(10, 2);
        modelBuilder.Entity<Examination>().Property(x => x.PassingMarks).HasPrecision(10, 2);
        modelBuilder.Entity<Examination>().HasIndex(x => new { x.IsPublished, x.StartsAtUtc, x.EndsAtUtc });
        modelBuilder.Entity<Examination>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Examinations_Schedule", "\"StartsAtUtc\" < \"EndsAtUtc\"");
            t.HasCheckConstraint("CK_Examinations_PassingMarks", "\"PassingMarks\" >= 0 AND \"PassingMarks\" <= \"TotalMarks\"");
            t.HasCheckConstraint("CK_Examinations_Duration", "\"DurationMinutes\" IS NULL OR \"DurationMinutes\" > 0");
        });
        modelBuilder.Entity<ExaminationQuestion>().HasKey(x => new { x.ExaminationId, x.QuestionId });
        modelBuilder.Entity<ExaminationQuestion>().Property(x => x.Marks).HasPrecision(8, 2);
        modelBuilder.Entity<ExaminationAssignment>().HasKey(x => new { x.ExaminationId, x.StudentId });
        modelBuilder.Entity<ExaminationAttempt>().HasIndex(x => new { x.ExaminationId, x.StudentId }).IsUnique();
        modelBuilder.Entity<ExaminationAttempt>().Property(x => x.Score).HasPrecision(10, 2);
        modelBuilder.Entity<StudentAnswer>().HasKey(x => new { x.AttemptId, x.QuestionId });
        modelBuilder.Entity<ExaminationResult>().HasKey(x => x.AttemptId);
        modelBuilder.Entity<ExaminationResult>().Property(x => x.MarksObtained).HasPrecision(10, 2);
        modelBuilder.Entity<ExaminationResult>().Property(x => x.TotalMarks).HasPrecision(10, 2);
        modelBuilder.Entity<ExaminationResult>().Property(x => x.Percentage).HasPrecision(6, 2);
        modelBuilder.Entity<MonitoringEvent>().HasIndex(x => new { x.AttemptId, x.Sequence }).IsUnique();
        modelBuilder.Entity<MonitoringEvent>().HasIndex(x => new { x.AttemptId, x.OccurredAtUtc });
    }
}
