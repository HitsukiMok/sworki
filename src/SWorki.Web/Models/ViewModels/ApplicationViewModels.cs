namespace SWorki.Web.Models.ViewModels
{
    // FR-06-AC6: one row of the student's application tracker
    public sealed class StudentApplicationItem
    {
        public int ApplicationId { get; init; }
        public int JobId { get; init; }
        public string JobTitle { get; init; } = string.Empty;
        public string CompanyName { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public DateTime AppliedAt { get; init; }
        public DateTime UpdatedAt { get; init; }
    }

    // FR-06-AC6, NFR-05: an applicant as the hiring employer sees them (FSD §7.2: name, college, year level, skills)
    public sealed class EmployerApplicantItem
    {
        public int ApplicationId { get; init; }
        public string StudentName { get; init; } = string.Empty;
        public string College { get; init; } = string.Empty;
        public string YearLevel { get; init; } = string.Empty;
        public IReadOnlyList<string> Skills { get; init; } = [];
        public IReadOnlyList<string> ChosenShifts { get; init; } = [];
        public string Status { get; init; } = string.Empty;
        public DateTime AppliedAt { get; init; }
        public DateTime UpdatedAt { get; init; }
    }

    public sealed class EmployerApplicantsViewModel
    {
        public int JobId { get; init; }
        public string JobTitle { get; init; } = string.Empty;
        public IReadOnlyList<EmployerApplicantItem> Applicants { get; init; } = [];
    }
}
