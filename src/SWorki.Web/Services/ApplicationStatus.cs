namespace SWorki.Web.Services
{
    // FSD §4.1 FR-06 / §7.2: Job Application statuses and the only changes allowed between them
    public static class ApplicationStatus
    {
        public const string Pending = "Pending";
        public const string Shortlisted = "Shortlisted";
        public const string Hired = "Hired";
        public const string Declined = "Declined";
        public const string Withdrawn = "Withdrawn";

        // FR-06-AC3, FR-06-AC5: Hired and Declined are final
        public static bool EmployerCanChange(string from, string to) => (from, to) switch
        {
            (Pending, Shortlisted) or (Pending, Declined) => true,
            (Shortlisted, Hired) or (Shortlisted, Declined) => true,
            _ => false
        };

        // FR-06-AC4, FR-06-AC5: the student may only withdraw a Pending application
        public static bool StudentCanWithdraw(string from) => from == Pending;
    }
}
