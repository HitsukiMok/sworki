using Microsoft.Extensions.Options;
using SWorki.Web.Models.ViewModels;

namespace SWorki.Web.Services
{
    public class MatchingService
    {
        private readonly MatchingOptions _options;

        public MatchingService(IOptions<MatchingOptions>? options = null)
        {
            _options = options?.Value ?? new MatchingOptions();
        }

        public IReadOnlyList<MatchedJobItem> RankMatches(
            MatchingStudentContext student,
            IEnumerable<MatchingJobCandidate> jobs)
        {
            ArgumentNullException.ThrowIfNull(student);
            ArgumentNullException.ThrowIfNull(jobs);

            var passed = new List<(MatchingJobCandidate Job, List<MatchingShiftItem> FittingShifts, double SkillFactor, double ShiftFitFactor, double LocationFactor)>();

            foreach (var job in jobs)
            {
                if (TryEvaluateHardFilter(student, job, out var fittingShifts, out var skillFactor, out var shiftFitFactor, out var locationFactor))
                {
                    passed.Add((job, fittingShifts, skillFactor, shiftFitFactor, locationFactor));
                }
            }

            if (passed.Count == 0)
            {
                return [];
            }

            var maxRate = passed.Max(x => x.Job.HourlyRate);

            var results = passed.Select(item =>
            {
                var payFactor = maxRate > 0m
                    ? (double)(item.Job.HourlyRate / maxRate)
                    : 0.0;

                var rawScore =
                    (_options.SkillWeight * item.SkillFactor) +
                    (_options.ShiftFitWeight * item.ShiftFitFactor) +
                    (_options.LocationWeight * item.LocationFactor) +
                    (_options.PayWeight * payFactor);

                // FR-05-AC9: FSD §4.1 score is the weighted sum itself, rounded to a whole number from 0 to 100.
                var roundedScore = (int)Math.Clamp(Math.Round(rawScore, MidpointRounding.AwayFromZero), 0, 100);

                var matchedSkills = item.Job.RequiredSkillIds.Count == 0
                    ? 0
                    : item.Job.RequiredSkillIds.Distinct().Count(id => student.SkillIds.Contains(id));

                var reason = item.Job.RequiredSkillIds.Count == 0
                    ? $"No required skills · {item.FittingShifts.Count} of {item.Job.Shifts.Count} shifts fit · {item.Job.WorkMode}"
                    : $"{matchedSkills} of {item.Job.RequiredSkillIds.Distinct().Count()} skills · {item.FittingShifts.Count} of {item.Job.Shifts.Count} shifts fit · {item.Job.WorkMode}";

                return new MatchedJobItem
                {
                    JobId = item.Job.JobId,
                    Title = item.Job.Title,
                    HourlyRate = item.Job.HourlyRate,
                    WorkMode = item.Job.WorkMode,
                    Address = item.Job.Address,
                    ScheduleType = item.Job.ScheduleType,
                    MinShifts = item.Job.MinShifts,
                    Score = roundedScore,
                    Reason = reason,
                    CreatedAt = item.Job.CreatedAt,
                    FittingShiftsCount = item.FittingShifts.Count,
                    TotalShiftsCount = item.Job.Shifts.Count,
                    FittingShiftIds = item.FittingShifts.Select(s => s.ShiftId).ToList()
                };
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.CreatedAt)
            .ThenBy(x => x.JobId)
            .ToList();

            return results;
        }

        public ApplyEligibilityResult EvaluateForApply(
            MatchingStudentContext student,
            MatchingJobCandidate job,
            IEnumerable<MatchingJobCandidate>? peerActiveJobs = null)
        {
            ArgumentNullException.ThrowIfNull(student);
            ArgumentNullException.ThrowIfNull(job);

            if (!TryEvaluateHardFilter(student, job, out var fittingShifts, out var skillFactor, out var shiftFitFactor, out var locationFactor, out var rejectionReason))
            {
                return new ApplyEligibilityResult
                {
                    CanApply = false,
                    Reason = rejectionReason
                };
            }

            var pool = (peerActiveJobs ?? []).Append(job);
            var ranked = RankMatches(student, pool);
            var matched = ranked.FirstOrDefault(r => r.JobId == job.JobId);

            return new ApplyEligibilityResult
            {
                CanApply = true,
                Reason = matched?.Reason ?? $"{fittingShifts.Count} of {job.Shifts.Count} shifts fit · {job.WorkMode}",
                Match = matched
            };
        }

        private static bool TryEvaluateHardFilter(
            MatchingStudentContext student,
            MatchingJobCandidate job,
            out List<MatchingShiftItem> fittingShifts,
            out double skillFactor,
            out double shiftFitFactor,
            out double locationFactor)
        {
            return TryEvaluateHardFilter(student, job, out fittingShifts, out skillFactor, out shiftFitFactor, out locationFactor, out _);
        }

        private static bool TryEvaluateHardFilter(
            MatchingStudentContext student,
            MatchingJobCandidate job,
            out List<MatchingShiftItem> fittingShifts,
            out double skillFactor,
            out double shiftFitFactor,
            out double locationFactor,
            out string rejectionReason)
        {
            fittingShifts = [];
            skillFactor = 0.0;
            shiftFitFactor = 0.0;
            locationFactor = 0.0;
            rejectionReason = string.Empty;

            if (!string.Equals(job.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                rejectionReason = "Job is not active.";
                return false;
            }

            if (job.Openings <= 0)
            {
                rejectionReason = "No openings left.";
                return false;
            }

            if (student.AppliedJobIds.Contains(job.JobId))
            {
                rejectionReason = "Already applied to this job.";
                return false;
            }

            if (job.Shifts.Count == 0)
            {
                rejectionReason = "Job has no shifts.";
                return false;
            }

            var isRemote = string.Equals(job.WorkMode, "Remote", StringComparison.OrdinalIgnoreCase);
            var bufferMinutes = isRemote ? 0 : Math.Max(0, student.TravelBufferMinutes);
            var buffer = TimeSpan.FromMinutes(bufferMinutes);

            var earliest = student.EarliestWorkTime;
            var latest = student.LatestWorkTime;

            foreach (var shift in job.Shifts)
            {
                if (shift.EndTime <= shift.StartTime)
                {
                    continue;
                }

                if (shift.StartTime < earliest || shift.EndTime > latest)
                {
                    continue;
                }

                var bufferedStart = shift.StartTime - buffer;
                var bufferedEnd = shift.EndTime + buffer;

                var conflictsWithClass = student.ClassBlocks.Any(c =>
                    string.Equals(c.DayOfWeek, shift.DayOfWeek, StringComparison.OrdinalIgnoreCase) &&
                    RangesOverlap(bufferedStart, bufferedEnd, c.StartTime, c.EndTime));

                if (!conflictsWithClass)
                {
                    fittingShifts.Add(shift);
                }
            }

            var isFixed = string.Equals(job.ScheduleType, "Fixed", StringComparison.OrdinalIgnoreCase);
            var isFlexible = string.Equals(job.ScheduleType, "Flexible", StringComparison.OrdinalIgnoreCase);

            double neededHours;
            if (isFixed)
            {
                if (fittingShifts.Count != job.Shifts.Count)
                {
                    rejectionReason = "Not all shifts fit a Fixed schedule.";
                    return false;
                }
                neededHours = job.Shifts.Sum(s => s.DurationHours);
                shiftFitFactor = 1.0;
            }
            else if (isFlexible)
            {
                // TODO(question): FSD says "at least Min_Shifts" and the form allows 0. We treat 0 as 1 so a job with no fitting shift stays hidden. Confirm with the group.
                var requiredMinShifts = Math.Max(1, job.MinShifts);
                if (fittingShifts.Count < requiredMinShifts)
                {
                    rejectionReason = $"Fewer fitting shifts than required minimum ({requiredMinShifts}).";
                    return false;
                }

                neededHours = fittingShifts
                    .OrderBy(s => s.DurationHours)
                    .ThenBy(s => s.ShiftId)
                    .Take(requiredMinShifts)
                    .Sum(s => s.DurationHours);

                shiftFitFactor = (double)fittingShifts.Count / job.Shifts.Count;
            }
            else
            {
                rejectionReason = "Unsupported schedule type.";
                return false;
            }

            if (student.AlreadyHiredHoursPerWeek + neededHours > student.MaxHoursPerWeek)
            {
                rejectionReason = "Exceeds maximum weekly hours.";
                return false;
            }

            var distinctSkills = job.RequiredSkillIds.Distinct().ToList();
            if (distinctSkills.Count == 0)
            {
                skillFactor = 1.0;
            }
            else
            {
                var matchedCount = distinctSkills.Count(id => student.SkillIds.Contains(id));
                skillFactor = (double)matchedCount / distinctSkills.Count;
            }

            var pref = student.LocationPreference?.Trim() ?? string.Empty;
            var locationMatches =
                string.Equals(pref, "Either", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pref, job.WorkMode, StringComparison.OrdinalIgnoreCase);
            locationFactor = locationMatches ? 1.0 : 0.0;

            rejectionReason = "Eligible";
            return true;
        }

        private static bool RangesOverlap(TimeSpan aStart, TimeSpan aEnd, TimeSpan bStart, TimeSpan bEnd)
        {
            return aStart < bEnd && bStart < aEnd;
        }
    }
}
