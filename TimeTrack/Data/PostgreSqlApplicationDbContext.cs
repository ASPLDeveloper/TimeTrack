using Microsoft.EntityFrameworkCore;
using TimeTrack.Web.Models;

namespace TimeTrack.Web.Data;

public sealed class PostgreSqlApplicationDbContext : ApplicationDbContext
{
    public PostgreSqlApplicationDbContext(DbContextOptions<PostgreSqlApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Timesheet>()
            .Property(timesheet => timesheet.RowVersion)
            .HasColumnType("bytea")
            .IsConcurrencyToken()
            .ValueGeneratedNever();
    }
}
