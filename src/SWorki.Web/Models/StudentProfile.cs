using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class StudentProfile
    {
        [Key]
        public int StudentId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser User { get; set; } = null!;

        public string Student_ID_Number { get; set; } = string.Empty;
        public string College { get; set; } = string.Empty;
        public string Year_Level { get; set; } = string.Empty;
        public TimeSpan Earliest_Work_Time { get; set; }
        public TimeSpan Latest_Work_Time { get; set; }
        public int Travel_Buffer_Minutes { get; set; }
        public int Max_Hours_Per_Week { get; set; }
        public string Location_Preference { get; set; } = string.Empty;
        public string Verification_Status { get; set; } = "Pending";
        public string? CoR_File_URL { get; set; }
    }
}