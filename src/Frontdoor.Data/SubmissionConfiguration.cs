using Frontdoor.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frontdoor.Data;

public sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> b)
    {
        b.ToTable("submissions");
        b.HasKey(s => s.Id);

        b.Property(s => s.Title).HasMaxLength(200).IsRequired();
        b.Property(s => s.SubmitterId).HasMaxLength(320).IsRequired();
        b.Property(s => s.OwningTeam).HasMaxLength(100).IsRequired();
        b.Property(s => s.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(s => s.CurrentCommit).HasMaxLength(64).IsRequired(); // Fits SHA-256 commit IDs as well as SHA-1
        b.Property(s => s.ApprovedCommit).HasMaxLength(64);
        b.Property(s => s.ApprovedBy).HasMaxLength(320);
        b.Property(s => s.PendingSignOff).HasMaxLength(2000);

        // Npgsql maps a uint row version to PostgreSQL's xmin system column, so there is no extra
        // column to maintain. Bailador's example uses byte[] with IsRowVersion(), which is the
        // SQL Server shape; on SQL Server, use that instead.
        b.Property(s => s.Version).IsRowVersion();

        // Events are handed to the outbox after saving and never stored on this table.
        b.Ignore(s => s.Events);

        // The review queue: one owning team's submissions waiting for a person.
        b.HasIndex(s => new { s.OwningTeam, s.Status });
        // "My submissions", for the web app and the MCP server's status tool.
        b.HasIndex(s => s.SubmitterId);
    }
}
