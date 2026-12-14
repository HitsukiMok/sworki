namespace SWorki.Web.Models.ViewModels
{
    public sealed class MatchingClassBlock
    {
        public string DayOfWeek { get; init; } = string.Empty;
        public TimeSpan StartTime { get; init; }
        public TimeSpan EndTime { get; init; }
    }

    public sealed class MatchingShiftItem
    {
        public int ShiftId { get; init; }
        public string DayOfWeek { get; init; } = string.Empty;
        public TimeSpan StartTime { get; init; }
        public TimeSpan EndTime { get; init; }

        public double DurationHours => Math.Max(0.0, (EndTime - StartTime).TotalHours);
    }

    public sealed class MatchingJobCandidate
    {
        public int JobId { get; init; }
        public int EmployerId { get; init; }
        public string Title { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public decimal HourlyRate { get; init; }
        public string WorkMode { get; init; } = string.Empty;
        public string Address { get; init; } = string.Empty;
        public int Openings { get; init; }
        public string ScheduleType { get; init; } = string.Empty;
        public int MinShifts { get; init; }
        public string Status { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        public IReadOnlyList<MatchingShiftItem> Shifts { get; init; } = [];
        public IReadOnlyCollection<int> RequiredSkillIds { get; init; } = [];
    }

    public sealed class MatchingStudentContext
    {
        public int StudentId { get; init; }
        public TimeSpan EarliestWorkTime { get; init; }
        public TimeSpan LatestWorkTime { get; init; }
        public int TravelBufferMinutes { get; init; }
        public int MaxHoursPerWeek { get; init; }
        public string LocationPreference { get; init; } = string.Empty;
        public IReadOnlyCollection<int> SkillIds { get; init; } = [];
        public IReadOnlyList<MatchingClassBlock> ClassBlocks { get; init; } = [];
        public IReadOnlyCollection<int> AppliedJobIds { get; init; } = [];
        public double AlreadyHiredHoursPerWeek { get; init; }
    }

    public sealed class MatchedJobItem
    {
        public int JobId { get; init; }
        public string Title { get; init; } = string.Empty;
        public decimal HourlyRate { get; init; }
        public string WorkMode { get; init; } = string.Empty;
        public string Address { get; init; } = string.Empty;
        public string ScheduleType { get; init; } = string.Empty;
        public int MinShifts { get; init; }
        public int Score { get; init; }
        public string Reason { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        public int FittingShiftsCount { get; init; }
        public int TotalShiftsCount { get; init; }
        public IReadOnlyList<int> FittingShiftIds { get; init; } = [];
    }

    public sealed class ApplyEligibilityResult
    {
        public bool CanApply { get; init; }
        public string Reason { get; init; } = string.Empty;
        public MatchedJobItem? Match { get; init; }
    }
}