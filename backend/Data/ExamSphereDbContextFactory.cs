using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ExamSphere.Api.Data;

public sealed class ExamSphereDbContextFactory : IDesignTimeDbContextFactory<ExamSphereDbContext>
{
    public ExamSphereDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Database=examsphere_design_time;Username=design_time";
        var options = new DbContextOptionsBuilder<ExamSphereDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new ExamSphereDbContext(options);
    }
}
