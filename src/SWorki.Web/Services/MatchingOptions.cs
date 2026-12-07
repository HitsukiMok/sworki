namespace SWorki.Web.Services
{
    public class MatchingOptions
    {
        public double SkillWeight { get; set; } = 50.0;
        public double ShiftFitWeight { get; set; } = 25.0;
        public double LocationWeight { get; set; } = 15.0;
        public double PayWeight { get; set; } = 10.0;
    }
}