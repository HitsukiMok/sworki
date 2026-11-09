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

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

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
        }
    }
}