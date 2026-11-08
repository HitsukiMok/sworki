using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Models;

namespace SWorki.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<EmployerProfile> EmployerProfiles => Set<EmployerProfile>();
    public DbSet<ClassBlock> ClassBlocks => Set<ClassBlock>();
    public DbSet<SkillTags> SkillTags => Set<SkillTags>();
    public DbSet<StudentSkill> StudentSkills => Set<StudentSkill>();
    public DbSet<JobSkill> JobSkills => Set<JobSkill>();
    public DbSet<JobListing> JobListings => Set<JobListing>();
    public DbSet<JobShift> JobShifts => Set<JobShift>();
    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<ApplicationShift> ApplicationShifts => Set<ApplicationShift>();
    public DbSet<ApprovedSchoolDomain> ApprovedSchoolDomains => Set<ApprovedSchoolDomain>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Configure Many-to-Many composite primary keys
        builder.Entity<StudentSkill>()
            .HasKey(ss => new { ss.StudentId, ss.SkillTagId });

        builder.Entity<JobSkill>()
            .HasKey(js => new { js.JobId, js.SkillTagId });

        builder.Entity<ApplicationShift>()
            .HasKey(as_ => new { as_.ApplicationId, as_.ShiftId });

        // Explicitly set Restrict (No Action) to avoid SQL Server multiple cascade delete paths
        builder.Entity<JobApplication>()
            .HasOne(ja => ja.StudentProfile)
            .WithMany(s => s.JobApplications)
            .HasForeignKey(ja => ja.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<ApplicationShift>()
            .HasOne(as_ => as_.JobApplication)
            .WithMany(ja => ja.ApplicationShifts)
            .HasForeignKey(as_ => as_.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<ApplicationShift>()
            .HasOne(as_ => as_.JobShift)
            .WithMany(js => js.ApplicationShifts)
            .HasForeignKey(as_ => as_.ShiftId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<StudentSkill>()
            .HasOne(ss => ss.StudentProfile)
            .WithMany(s => s.StudentSkills)
            .HasForeignKey(ss => ss.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<StudentSkill>()
            .HasOne(ss => ss.SkillTag)
            .WithMany(st => st.StudentSkills)
            .HasForeignKey(ss => ss.SkillTagId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<JobSkill>()
            .HasOne(js => js.JobListing)
            .WithMany(jl => jl.JobSkills)
            .HasForeignKey(js => js.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<JobSkill>()
            .HasOne(js => js.SkillTag)
            .WithMany(st => st.JobSkills)
            .HasForeignKey(js => js.SkillTagId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}