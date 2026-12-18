using MatchATician.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Candidate> Candidates { get; set; }
        public DbSet<Platform> Platforms { get; set; }
        public DbSet<CandidatePlatform> CandidatePlatforms { get; set; }
        public DbSet<Slate> Slates { get; set; }
        public DbSet<SlatePick> SlatePicks { get; set; }
        public DbSet<Promise> Promises { get; set; }
        public DbSet<Credential> Credentials { get; set; }
        public DbSet<VoterFeedback> VoterFeedbacks { get; set; }
        public DbSet<SystemSetting> SystemSettings { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<PromiseHistory> PromiseHistories { get; set; }
        public DbSet<ContactSubmission> ContactSubmissions { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Composite primary key for CandidatePlatform join table
            builder.Entity<CandidatePlatform>()
                .HasKey(cp => new { cp.CandidateId, cp.PlatformId });

            // Unique index on SlateId + CandidateId so a user cannot pick the same candidate twice
            builder.Entity<SlatePick>()
                .HasIndex(sp => new { sp.SlateId, sp.CandidateId })
                .IsUnique();

            builder.Entity<Credential>()
                .HasIndex(credential => new { credential.CandidateId, credential.Title })
                .IsUnique();

            builder.Entity<Slate>()
                .HasIndex(s => s.ShareToken)
                .IsUnique()
                .HasFilter("[ShareToken] IS NOT NULL");
        }
    }
}
