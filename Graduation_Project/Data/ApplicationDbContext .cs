using System.Collections.Generic;
using System.Reflection.Emit;
using GraduationProject.Models;
using GraduationProject.Models.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GraduationProject.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<StudentProfile> StudentProfiles { get; set; }
        public DbSet<CompanyProfile> CompanyProfiles { get; set; }
        public DbSet<Skill> Skills { get; set; }
        public DbSet<StudentSkill> StudentSkills { get; set; }
        public DbSet<Project> Projects { get; set; }
        public DbSet<ProjectEvaluation> ProjectEvaluations { get; set; }
        public DbSet<Opportunity> Opportunities { get; set; }
        public DbSet<Application> Applications { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<Message> Messages { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // StudentProfile <-> ApplicationUser (1:1)
            builder.Entity<StudentProfile>()
                .HasOne(sp => sp.User)
                .WithOne(u => u.StudentProfile)
                .HasForeignKey<StudentProfile>(sp => sp.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // CompanyProfile <-> ApplicationUser (1:1)
            builder.Entity<CompanyProfile>()
                .HasOne(cp => cp.User)
                .WithOne(u => u.CompanyProfile)
                .HasForeignKey<CompanyProfile>(cp => cp.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Match score columns are percentages in 0-100 with two decimals.
            // Declared explicitly so values are not silently truncated by the default.
            builder.Entity<Application>().Property(a => a.MatchPercentage).HasPrecision(5, 2);
            builder.Entity<Application>().Property(a => a.TechnicalSkillFitScore).HasPrecision(5, 2);
            builder.Entity<Application>().Property(a => a.ProjectQualityScore).HasPrecision(5, 2);
            builder.Entity<Application>().Property(a => a.DomainRelevanceScore).HasPrecision(5, 2);
            builder.Entity<ProjectEvaluation>().Property(p => p.Score).HasPrecision(5, 2);

            // StudentSkill many-to-many
            builder.Entity<StudentSkill>()
                .HasKey(ss => new { ss.StudentProfileId, ss.SkillId });

            builder.Entity<StudentSkill>()
                .HasOne(ss => ss.StudentProfile)
                .WithMany(sp => sp.StudentSkills)
                .HasForeignKey(ss => ss.StudentProfileId);

            builder.Entity<StudentSkill>()
                .HasOne(ss => ss.Skill)
                .WithMany(s => s.StudentSkills)
                .HasForeignKey(ss => ss.SkillId);

            // StudentProfile -> Projects (1:M)
            builder.Entity<Project>()
                .HasOne(p => p.StudentProfile)
                .WithMany(sp => sp.Projects)
                .HasForeignKey(p => p.StudentProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            // Project -> ProjectEvaluation (1:1)
            builder.Entity<Project>()
                .HasOne(p => p.ProjectEvaluation)
                .WithOne(pe => pe.Project)
                .HasForeignKey<ProjectEvaluation>(pe => pe.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            // CompanyProfile -> Opportunities (1:M)
            builder.Entity<Opportunity>()
                .HasOne(o => o.CompanyProfile)
                .WithMany(cp => cp.Opportunities)
                .HasForeignKey(o => o.CompanyProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            // StudentProfile -> Applications (1:M)
            builder.Entity<Application>()
                .HasOne(a => a.StudentProfile)
                .WithMany(sp => sp.Applications)
                .HasForeignKey(a => a.StudentProfileId)
                // Cascade, so withdrawal removes a student's applications and their match
                // scores with the profile. This was Restrict, which meant there was no way
                // to delete a student who had ever applied for anything.
                .OnDelete(DeleteBehavior.Cascade);

            // Opportunity -> Applications (1:M)
            builder.Entity<Application>()
                .HasOne(a => a.Opportunity)
                .WithMany(o => o.Applications)
                .HasForeignKey(a => a.OpportunityId)
                .OnDelete(DeleteBehavior.Cascade);

            // منع تكرار التقديم على نفس الفرصة لنفس الطالب
            builder.Entity<Application>()
                .HasIndex(a => new { a.StudentProfileId, a.OpportunityId })
                .IsUnique();

            // Notification -> User
            builder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Message -> Application
            builder.Entity<Message>()
                .HasOne(m => m.Application)
                .WithMany()
                .HasForeignKey(m => m.ApplicationId)
                .OnDelete(DeleteBehavior.Cascade);

            // Message -> SenderUser
            builder.Entity<Message>()
                .HasOne(m => m.SenderUser)
                .WithMany()
                .HasForeignKey(m => m.SenderUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Message -> ReceiverUser
            builder.Entity<Message>()
                .HasOne(m => m.ReceiverUser)
                .WithMany()
                .HasForeignKey(m => m.ReceiverUserId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}   