using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;

namespace SWorki.Web.Services
{
    public static class ClassBlockValidator
    {
        public static readonly string[] AllowedDays =
        {
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
        };

        public static string? NormalizeDay(string? day)
        {
            if (string.IsNullOrWhiteSpace(day))
                return null;

            return AllowedDays.FirstOrDefault(d =>
                string.Equals(d, day.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public static string? Validate(
            ClassBlockInputModel input,
            IEnumerable<ClassBlock> existingStudentBlocks,
            int? ignoreBlockId = null)
        {
            var normalizedDay = NormalizeDay(input.DayOfWeek);
            if (normalizedDay == null)
                return "Day must be from Monday to Saturday.";

            if (string.IsNullOrWhiteSpace(input.CourseCode))
                return "Course code is required.";

            if (input.EndTime <= input.StartTime)
                return "End time must be after start time.";

            double newStart = input.StartTime.TotalMinutes;
            double newEnd = input.EndTime.TotalMinutes;

            foreach (var block in existingStudentBlocks)
            {
                if (ignoreBlockId.HasValue && block.Block_ID == ignoreBlockId.Value)
                    continue;

                var blockDay = NormalizeDay(block.Day_Of_Week) ?? block.Day_Of_Week;
                if (!string.Equals(blockDay, normalizedDay, StringComparison.OrdinalIgnoreCase))
                    continue;

                double existingStart = block.Start_Time.TotalMinutes;
                double existingEnd = block.End_Time.TotalMinutes;

                if (newStart < existingEnd && existingStart < newEnd)
                    return $"Class overlaps with {block.Course_Code} on {normalizedDay}.";
            }

            return null;
        }
    }
}
