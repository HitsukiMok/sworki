using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SWorki.Web.Migrations
{
    /// <inheritdoc />
    public partial class JobListingEmployerFk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JobListings_EmployerProfiles_EmployerProfileEmployer_ID",
                table: "JobListings");

            migrationBuilder.DropIndex(
                name: "IX_JobListings_EmployerProfileEmployer_ID",
                table: "JobListings");

            migrationBuilder.DropColumn(
                name: "EmployerProfileEmployer_ID",
                table: "JobListings");

            migrationBuilder.CreateIndex(
                name: "IX_JobListings_Employer_ID",
                table: "JobListings",
                column: "Employer_ID");

            migrationBuilder.AddForeignKey(
                name: "FK_JobListings_EmployerProfiles_Employer_ID",
                table: "JobListings",
                column: "Employer_ID",
                principalTable: "EmployerProfiles",
                principalColumn: "Employer_ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JobListings_EmployerProfiles_Employer_ID",
                table: "JobListings");

            migrationBuilder.DropIndex(
                name: "IX_JobListings_Employer_ID",
                table: "JobListings");

            migrationBuilder.AddColumn<int>(
                name: "EmployerProfileEmployer_ID",
                table: "JobListings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_JobListings_EmployerProfileEmployer_ID",
                table: "JobListings",
                column: "EmployerProfileEmployer_ID");

            migrationBuilder.AddForeignKey(
                name: "FK_JobListings_EmployerProfiles_EmployerProfileEmployer_ID",
                table: "JobListings",
                column: "EmployerProfileEmployer_ID",
                principalTable: "EmployerProfiles",
                principalColumn: "Employer_ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
