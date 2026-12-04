using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Models;

namespace SWorki.Web.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<StudentProfile> StudentProfiles { get; set; } = null!;
        public DbSet<ClassBlock> ClassBlocks { get; set; } = null!;
        public DbSet<EmployerProfile> EmployerProfiles { get; set; } = null!;
        public DbSet<SkillTags> SkillTags { get; set; } = null!;
        public DbSet<JobListing> JobListings { get; set; } = null!;
        public DbSet<JobShift> JobShifts { get; set; } = null!;
        public DbSet<JobApplication> JobApplications { get; set; } = null!;
        public DbSet<ApprovedSchoolDomain> ApprovedSchoolDomains { get; set; } = null!;
        public DbSet<StudentSkill> StudentSkills { get; set; } = null!;
        public DbSet<JobSkill> JobSkills { get; set; } = null!;
        public DbSet<ApplicationShift> ApplicationShifts { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // FR-04: JobListing.Employer_ID is the FK to EmployerProfile (EF would otherwise add a shadow EmployerProfileEmployer_ID)
            builder.Entity<JobListing>()
                .HasOne(j => j.EmployerProfile)
                .WithMany()
                .HasForeignKey(j => j.Employer_ID);

            // Iwasan ang multiple cascade paths sa JobApplication at ClassBlock
            builder.Entity<JobApplication>()
                .HasOne(ja => ja.StudentProfile)
                .WithMany()
                .HasForeignKey(ja => ja.Student_ID)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ClassBlock>()
                .HasOne(cb => cb.StudentProfile)
                .WithMany()
                .HasForeignKey(cb => cb.Student_ID)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<JobApplication>()
                .HasOne(ja => ja.JobListing)
                .WithMany()
                .HasForeignKey(ja => ja.Job_ID)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<JobShift>()
                .HasOne(js => js.JobListing)
                .WithMany()
                .HasForeignKey(js => js.Job_ID)
                .OnDelete(DeleteBehavior.Cascade);

            // FR-02: each account has one matching profile record (FSD §4.1), so UserId is unique
            builder.Entity<StudentProfile>().HasIndex(p => p.UserId).IsUnique();
            builder.Entity<EmployerProfile>().HasIndex(p => p.UserId).IsUnique();

            // FSD §7.2 join tables: composite primary keys
            builder.Entity<StudentSkill>().HasKey(ss => new { ss.Student_ID, ss.Skill_ID });
            builder.Entity<JobSkill>().HasKey(js => new { js.Job_ID, js.Skill_ID });
            builder.Entity<ApplicationShift>().HasKey(a => new { a.Application_ID, a.Shift_ID });

            builder.Entity<StudentSkill>().HasOne(ss => ss.StudentProfile).WithMany().HasForeignKey(ss => ss.Student_ID);
            builder.Entity<StudentSkill>().HasOne(ss => ss.SkillTag).WithMany().HasForeignKey(ss => ss.Skill_ID);
            builder.Entity<JobSkill>().HasOne(js => js.JobListing).WithMany().HasForeignKey(js => js.Job_ID);
            builder.Entity<JobSkill>().HasOne(js => js.SkillTag).WithMany().HasForeignKey(js => js.Skill_ID);
            builder.Entity<ApplicationShift>().HasOne(a => a.JobApplication).WithMany().HasForeignKey(a => a.Application_ID);
            // Restrict: a listing already cascades to its shifts, so a second cascade path would be rejected by SQL Server
            builder.Entity<ApplicationShift>().HasOne(a => a.JobShift).WithMany().HasForeignKey(a => a.Shift_ID)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}