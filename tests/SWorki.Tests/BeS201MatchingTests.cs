using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SWorki.Web.Controllers;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;
using SWorki.Web.Services;
using System.Runtime.CompilerServices;

namespace SWorki.Tests
{
    public class BeS201MatchingTests
    {
        private sealed class TestUserStore : IUserStore<ApplicationUser>
        {
            public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) =>
                Task.FromResult(user.Id);

            public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
                Task.FromResult(user.UserName);

            public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken)
            {
                user.UserName = userName;
                return Task.CompletedTask;
            }

            public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
                Task.FromResult(user.NormalizedUserName);

            public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken)
            {
                user.NormalizedUserName = normalizedName;
                return Task.CompletedTask;
            }

            public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
                Task.FromResult(IdentityResult.Success);

            public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
                Task.FromResult(IdentityResult.Success);

            public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken) =>
                Task.FromResult(IdentityResult.Success);

            public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
                Task.FromResult<ApplicationUser?>(null);

            public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
                Task.FromResult<ApplicationUser?>(null);

            public void Dispose()
            {
            }
        }

        private static MatchingStudentContext DefaultStudent(
            int travelBufferMinutes = 30,
            TimeSpan? earliest = null,
            TimeSpan? latest = null,
            int maxHoursPerWeek = 20,
            string locationPreference = "Either",
            IEnumerable<int>? skillIds = null,
            IEnumerable<MatchingClassBlock>? classBlocks = null,
            IEnumerable<int>? appliedJobIds = null,
            double alreadyHiredHoursPerWeek = 0)
        {
            return new MatchingStudentContext
            {
                StudentId = 1,
                EarliestWorkTime = earliest ?? new TimeSpan(7, 0, 0),
                LatestWorkTime = latest ?? new TimeSpan(22, 0, 0),
                TravelBufferMinutes = travelBufferMinutes,
                MaxHoursPerWeek = maxHoursPerWeek,
                LocationPreference = locationPreference,
                SkillIds = skillIds?.ToArray() ?? [],
                ClassBlocks = classBlocks?.ToArray() ??
                [
                    new MatchingClassBlock
                    {
                        DayOfWeek = "Monday",
                        StartTime = new TimeSpan(13, 0, 0),
                        EndTime = new TimeSpan(16, 0, 0)
                    }
                ],
                AppliedJobIds = appliedJobIds?.ToArray() ?? [],
                AlreadyHiredHoursPerWeek = alreadyHiredHoursPerWeek
            };
        }

        private static MatchingJobCandidate MakeJob(
            int id,
            string workMode,
            string scheduleType,
            IEnumerable<(int ShiftId, string Day, int StartH, int StartM, int EndH, int EndM)> shifts,
            int minShifts = 1,
            decimal hourlyRate = 100m,
            int openings = 2,
            string status = "Active",
            DateTime? createdAt = null,
            IEnumerable<int>? requiredSkillIds = null)
        {
            return new MatchingJobCandidate
            {
                JobId = id,
                EmployerId = 1,
                Title = $"Job {id}",
                Description = "Test job",
                HourlyRate = hourlyRate,
                WorkMode = workMode,
                Address = workMode == "On-site" ? "Manila" : "",
                Openings = openings,
                ScheduleType = scheduleType,
                MinShifts = minShifts,
                Status = status,
                CreatedAt = createdAt ?? new DateTime(2026, 11, 18, 8, 0, 0, DateTimeKind.Utc),
                Shifts = shifts.Select(s => new MatchingShiftItem
                {
                    ShiftId = s.ShiftId,
                    DayOfWeek = s.Day,
                    StartTime = new TimeSpan(s.StartH, s.StartM, 0),
                    EndTime = new TimeSpan(s.EndH, s.EndM, 0)
                }).ToList(),
                RequiredSkillIds = requiredSkillIds?.ToArray() ?? []
            };
        }

        private static StudentController CreateStudentController(ApplicationDbContext db, string userId)
        {
            var store = new TestUserStore();
            var userManager = new UserManager<ApplicationUser>(
                store,
                Options.Create(new IdentityOptions()),
                new PasswordHasher<ApplicationUser>(),
                [],
                [],
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null!,
                NullLogger<UserManager<ApplicationUser>>.Instance);

            var signInManager = (SignInManager<ApplicationUser>)RuntimeHelpers.GetUninitializedObject(typeof(SignInManager<ApplicationUser>));
            var matchingService = new MatchingService(Options.Create(new MatchingOptions()));
            var controller = new StudentController(userManager, signInManager, db, matchingService)

            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(
                        [
                            new Claim(ClaimTypes.NameIdentifier, userId),
                            new Claim(ClaimTypes.Role, "Student")
                        ], "TestAuth"))
                    }
                }
            };

            return controller;
        }

        [Test]
        public void T01_OnsiteMon0900To1200_With30MinBufferBefore1300Class_Shown()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(travelBufferMinutes: 30);
            var job = MakeJob(1, "On-site", "Fixed", [(1, "Monday", 9, 0, 12, 0)]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Has.Exactly(1).Items);
            Assert.That(matches[0].JobId, Is.EqualTo(1));
        }

        [Test]
        public void T02_OnsiteMon1000To1245_With30MinBufferBefore1300Class_Hidden()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(travelBufferMinutes: 30);
            var job = MakeJob(2, "On-site", "Fixed", [(2, "Monday", 10, 0, 12, 45)]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Is.Empty);
        }

        [Test]
        public void T03_OnsiteMon1600To2000_After1600ClassWith30MinBuffer_Hidden()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(travelBufferMinutes: 30);
            var job = MakeJob(3, "On-site", "Fixed", [(3, "Monday", 16, 0, 20, 0)]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Is.Empty);
        }

        [Test]
        public void T04_RemoteMon1600To2000_After1600ClassWith30MinBuffer_Shown()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(travelBufferMinutes: 30);
            var job = MakeJob(4, "Remote", "Fixed", [(4, "Monday", 16, 0, 20, 0)]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Has.Exactly(1).Items);
            Assert.That(matches[0].JobId, Is.EqualTo(4));
        }

        [Test]
        public void T05_OnsiteMon1259To1301_ZeroBuffer_OneMinuteOverlap_Hidden()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(travelBufferMinutes: 0);
            var job = MakeJob(5, "On-site", "Fixed", [(5, "Monday", 12, 59, 13, 1)]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Is.Empty);
        }

        [Test]
        public void T06_FixedJobWithOneConflictingShift_Hidden()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(travelBufferMinutes: 30);
            var job = MakeJob(
                6,
                "On-site",
                "Fixed",
                [
                    (61, "Monday", 9, 0, 11, 0),
                    (62, "Monday", 14, 0, 17, 0)
                ]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Is.Empty);
        }

        [Test]
        public void T07_FlexibleJobWithOneConflictingShift_MinShifts1_ShownWithHalfShiftFit()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(travelBufferMinutes: 30, skillIds: [1]);
            // Skill=1.0 (50), ShiftFit=0.5 (12.5), Location=1.0 (15), Pay=1.0 (10) => 87.5 -> 88
            var job = MakeJob(
                7,
                "On-site",
                "Flexible",
                [
                    (71, "Monday", 9, 0, 11, 0),
                    (72, "Monday", 14, 0, 17, 0)
                ],
                minShifts: 1,
                requiredSkillIds: [1]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Has.Exactly(1).Items);
            Assert.That(matches[0].FittingShiftsCount, Is.EqualTo(1));
            Assert.That(matches[0].TotalShiftsCount, Is.EqualTo(2));
            // FSD T-07: shown with shift fit 0.5
            Assert.That((double)matches[0].FittingShiftsCount / matches[0].TotalShiftsCount, Is.EqualTo(0.5));
            Assert.That(matches[0].Score, Is.EqualTo(88));
        }

        [Test]
        public void T08_ExceedsWeeklyHoursIncludingAlreadyHired_Hidden()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(maxHoursPerWeek: 10, alreadyHiredHoursPerWeek: 7);
            var job = MakeJob(8, "Remote", "Fixed", [(8, "Tuesday", 9, 0, 13, 0)]); // 4h + 7h = 11h > 10h

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Is.Empty);
        }

        [Test]
        public void T09_JobWithNoRequiredSkillTags_SkillFactorIsOne()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(skillIds: [], locationPreference: "Remote");
            // Skill=1.0 (50), ShiftFit=1.0 (25), Location=1.0 (15), Pay=1.0 (10) => 100
            var job = MakeJob(9, "Remote", "Fixed", [(9, "Tuesday", 9, 0, 11, 0)], requiredSkillIds: []);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Has.Exactly(1).Items);
            Assert.That(matches[0].Score, Is.EqualTo(100));
            Assert.That(matches[0].Reason, Does.Contain("No required skills"));
        }

        [Test]
        public void T10_ShiftStartsBeforeEarliestWorkTime_Hidden()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(earliest: new TimeSpan(7, 0, 0), latest: new TimeSpan(22, 0, 0));
            var job = MakeJob(10, "Remote", "Fixed", [(10, "Tuesday", 6, 0, 8, 0)]);

            var matches = sut.RankMatches(student, [job]);

            Assert.That(matches, Is.Empty);
        }

        [Test]
        public void T11_EvaluateForApply_RefusesWhenNewlyAddedClassConflicts()
        {
            var sut = new MatchingService();
            var job = MakeJob(11, "On-site", "Fixed", [(11, "Wednesday", 9, 0, 12, 0)]);

            var beforeClass = DefaultStudent(travelBufferMinutes: 30, classBlocks: []);
            var eligibleBefore = sut.EvaluateForApply(beforeClass, job);
            Assert.That(eligibleBefore.CanApply, Is.True);

            var afterClassAdded = DefaultStudent(
                travelBufferMinutes: 30,
                classBlocks:
                [
                    new MatchingClassBlock
                    {
                        DayOfWeek = "Wednesday",
                        StartTime = new TimeSpan(12, 0, 0),
                        EndTime = new TimeSpan(14, 0, 0)
                    }
                ]);

            var eligibleAfter = sut.EvaluateForApply(afterClassAdded, job);
            Assert.That(eligibleAfter.CanApply, Is.False);
        }

        [Test]
        public void FR05_AC9_TieBreaker_NewerCreatedAtListedFirst()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(skillIds: [1], locationPreference: "Remote");

            var older = MakeJob(
                101,
                "Remote",
                "Fixed",
                [(101, "Tuesday", 9, 0, 11, 0)],
                hourlyRate: 150m,
                createdAt: new DateTime(2026, 11, 18, 10, 0, 0, DateTimeKind.Utc),
                requiredSkillIds: [1]);

            var newer = MakeJob(
                102,
                "Remote",
                "Fixed",
                [(102, "Tuesday", 9, 0, 11, 0)],
                hourlyRate: 150m,
                createdAt: new DateTime(2026, 11, 19, 10, 0, 0, DateTimeKind.Utc),
                requiredSkillIds: [1]);

            var ranked = sut.RankMatches(student, [older, newer]);

            Assert.That(ranked.Count, Is.EqualTo(2));
            Assert.That(ranked[0].JobId, Is.EqualTo(102));
            Assert.That(ranked[1].JobId, Is.EqualTo(101));
        }

        [Test]
        public void FR04_AC5_ClosedJobOrZeroOpenings_ExcludedFromMatches()
        {
            var sut = new MatchingService();
            var student = DefaultStudent(locationPreference: "Remote");

            var closedJob = MakeJob(201, "Remote", "Fixed", [(201, "Tuesday", 9, 0, 11, 0)], status: "Closed");
            var fullJob = MakeJob(202, "Remote", "Fixed", [(202, "Tuesday", 9, 0, 11, 0)], openings: 0);
            var validJob = MakeJob(203, "Remote", "Fixed", [(203, "Tuesday", 9, 0, 11, 0)], openings: 1, status: "Active");

            var ranked = sut.RankMatches(student, [closedJob, fullJob, validJob]);

            Assert.That(ranked, Has.Exactly(1).Items);
            var item = ranked.Single();
            Assert.That(item.JobId, Is.EqualTo(203));
        }

        [Test]
        public async Task FR04_AC5_JobWithNoRemainingOpeningsAfterHired_ExcludedFromMatches()
        {
            var dbName = $"SWorki_BeS201_Openings_{Guid.NewGuid():N}";
            var envConn = Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION");
            var connStr = !string.IsNullOrWhiteSpace(envConn)
                ? new SqlConnectionStringBuilder(envConn) { InitialCatalog = dbName }.ConnectionString
                : $"Server=(localdb)\\mssqllocaldb;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(connStr)
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                .Options;

            await using var db = new ApplicationDbContext(options);
            await db.Database.EnsureCreatedAsync();

            try
            {
                const string empUserId = "synthetic-emp-openings";
                const string otherStuUserId = "synthetic-stu-hired";
                const string targetStuUserId = "synthetic-stu-target";

                db.Users.AddRange(
                    new ApplicationUser
                    {
                        Id = empUserId,
                        UserName = $"synthetic.{empUserId}@example.com",
                        NormalizedUserName = $"SYNTHETIC.{empUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        Email = $"synthetic.{empUserId}@example.com",
                        NormalizedEmail = $"SYNTHETIC.{empUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        EmailConfirmed = true,
                        Is_Active = true
                    },
                    new ApplicationUser
                    {
                        Id = otherStuUserId,
                        UserName = $"synthetic.{otherStuUserId}@example.com",
                        NormalizedUserName = $"SYNTHETIC.{otherStuUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        Email = $"synthetic.{otherStuUserId}@example.com",
                        NormalizedEmail = $"SYNTHETIC.{otherStuUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        EmailConfirmed = true,
                        Is_Active = true
                    },
                    new ApplicationUser
                    {
                        Id = targetStuUserId,
                        UserName = $"synthetic.{targetStuUserId}@example.com",
                        NormalizedUserName = $"SYNTHETIC.{targetStuUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        Email = $"synthetic.{targetStuUserId}@example.com",
                        NormalizedEmail = $"SYNTHETIC.{targetStuUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        EmailConfirmed = true,
                        Is_Active = true
                    });

                var employer = new EmployerProfile
                {
                    UserId = empUserId,
                    Company_Name = "Synthetic Openings Co",
                    Business_Address = "Manila"
                };

                var hiredStudent = new StudentProfile
                {
                    UserId = otherStuUserId,
                    Student_ID_Number = "2023-99002-MN-0",
                    College = "CCIS",
                    Year_Level = "3",
                    Earliest_Work_Time = new TimeSpan(7, 0, 0),
                    Latest_Work_Time = new TimeSpan(22, 0, 0),
                    Travel_Buffer_Minutes = 30,
                    Max_Hours_Per_Week = 20,
                    Location_Preference = "Either"
                };

                var targetStudent = new StudentProfile
                {
                    UserId = targetStuUserId,
                    Student_ID_Number = "2023-99003-MN-0",
                    College = "CCIS",
                    Year_Level = "3",
                    Earliest_Work_Time = new TimeSpan(7, 0, 0),
                    Latest_Work_Time = new TimeSpan(22, 0, 0),
                    Travel_Buffer_Minutes = 30,
                    Max_Hours_Per_Week = 20,
                    Location_Preference = "Either"
                };

                db.EmployerProfiles.Add(employer);
                db.StudentProfiles.AddRange(hiredStudent, targetStudent);
                await db.SaveChangesAsync();

                var fullJob = new JobListing
                {
                    Employer_ID = employer.Employer_ID,
                    Title = "Already Filled Role",
                    Description = "1 opening already taken by Hired student",
                    Hourly_Rate = 120m,
                    Work_Mode = "Remote",
                    Address = "",
                    Openings = 1,
                    Schedule_Type = "Fixed",
                    Min_Shifts = 1,
                    Status = "Active",
                    Created_At = DateTime.UtcNow
                };

                var availableJob = new JobListing
                {
                    Employer_ID = employer.Employer_ID,
                    Title = "Still Open Role",
                    Description = "Has 1 remaining opening",
                    Hourly_Rate = 120m,
                    Work_Mode = "Remote",
                    Address = "",
                    Openings = 1,
                    Schedule_Type = "Fixed",
                    Min_Shifts = 1,
                    Status = "Active",
                    Created_At = DateTime.UtcNow.AddMinutes(1)
                };

                db.JobListings.AddRange(fullJob, availableJob);
                await db.SaveChangesAsync();

                db.JobShifts.AddRange(
                    new JobShift
                    {
                        Job_ID = fullJob.Job_ID,
                        Day_Of_Week = "Tuesday",
                        Start_Time = new TimeSpan(9, 0, 0),
                        End_Time = new TimeSpan(11, 0, 0)
                    },
                    new JobShift
                    {
                        Job_ID = availableJob.Job_ID,
                        Day_Of_Week = "Thursday",
                        Start_Time = new TimeSpan(9, 0, 0),
                        End_Time = new TimeSpan(11, 0, 0)
                    });

                db.JobApplications.Add(new JobApplication
                {
                    Job_ID = fullJob.Job_ID,
                    Student_ID = hiredStudent.StudentId,
                    Status = "Hired"
                });

                await db.SaveChangesAsync();

                var controller = CreateStudentController(db, targetStuUserId);
                var actionResult = await controller.Matches();

                Assert.That(actionResult, Is.TypeOf<ViewResult>());
                var viewResult = (ViewResult)actionResult;
                Assert.That(viewResult.Model, Is.InstanceOf<IReadOnlyList<MatchedJobItem>>());
                var matches = (IReadOnlyList<MatchedJobItem>)viewResult.Model!;

                Assert.That(matches, Has.Exactly(1).Items);
                Assert.That(matches[0].JobId, Is.EqualTo(availableJob.Job_ID));
                Assert.That(matches, Has.None.Matches<MatchedJobItem>(m => m?.JobId == fullJob.Job_ID));
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Test]
        public async Task NFR01_500ActiveSyntheticJobsOnLocalDb_ReturnsInUnderThreeSeconds()
        {
            var dbName = $"SWorki_BeS201_Perf_{Guid.NewGuid():N}";
            var envConn = Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION");
            var connStr = !string.IsNullOrWhiteSpace(envConn)
                ? new SqlConnectionStringBuilder(envConn) { InitialCatalog = dbName }.ConnectionString
                : $"Server=(localdb)\\mssqllocaldb;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(connStr)
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                .Options;

            await using var db = new ApplicationDbContext(options);
            await db.Database.EnsureCreatedAsync();

            try
            {
                var empUserId = "synthetic-emp-perf";
                var stuUserId = "synthetic-stu-perf";

                db.Users.AddRange(
                    new ApplicationUser
                    {
                        Id = empUserId,
                        UserName = $"synthetic.{empUserId}@example.com",
                        NormalizedUserName = $"SYNTHETIC.{empUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        Email = $"synthetic.{empUserId}@example.com",
                        NormalizedEmail = $"SYNTHETIC.{empUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        EmailConfirmed = true,
                        Is_Active = true
                    },
                    new ApplicationUser
                    {
                        Id = stuUserId,
                        UserName = $"synthetic.{stuUserId}@example.com",
                        NormalizedUserName = $"SYNTHETIC.{stuUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        Email = $"synthetic.{stuUserId}@example.com",
                        NormalizedEmail = $"SYNTHETIC.{stuUserId.ToUpperInvariant()}@EXAMPLE.COM",
                        EmailConfirmed = true,
                        Is_Active = true
                    });

                var employer = new EmployerProfile
                {
                    UserId = empUserId,
                    Company_Name = "Synthetic Perf Co",
                    Business_Address = "Manila"
                };

                var studentProfile = new StudentProfile
                {
                    UserId = stuUserId,
                    Student_ID_Number = "2023-99001-MN-0",
                    College = "CCIS",
                    Year_Level = "3",
                    Earliest_Work_Time = new TimeSpan(7, 0, 0),
                    Latest_Work_Time = new TimeSpan(22, 0, 0),
                    Travel_Buffer_Minutes = 30,
                    Max_Hours_Per_Week = 20,
                    Location_Preference = "Either"
                };

                db.EmployerProfiles.Add(employer);
                db.StudentProfiles.Add(studentProfile);
                await db.SaveChangesAsync();

                db.ClassBlocks.Add(new ClassBlock
                {
                    Student_ID = studentProfile.StudentId,
                    Course_Code = "COMP 20013",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(13, 0, 0),
                    End_Time = new TimeSpan(16, 0, 0)
                });

                var jobs = new List<JobListing>(500);
                var shifts = new List<JobShift>(500);
                var baseTime = new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc);

                for (var i = 0; i < 500; i++)
                {
                    jobs.Add(new JobListing
                    {
                        Employer_ID = employer.Employer_ID,
                        Title = $"Synthetic Role {i}",
                        Description = "Performance test job",
                        Hourly_Rate = 100m + (i % 50),
                        Work_Mode = i % 2 == 0 ? "Remote" : "On-site",
                        Address = i % 2 == 0 ? "" : "Manila",
                        Openings = 2,
                        Schedule_Type = "Fixed",
                        Min_Shifts = 1,
                        Status = "Active",
                        Created_At = baseTime.AddMinutes(i)
                    });
                }

                db.JobListings.AddRange(jobs);
                await db.SaveChangesAsync();

                for (var i = 0; i < jobs.Count; i++)
                {
                    shifts.Add(new JobShift
                    {
                        Job_ID = jobs[i].Job_ID,
                        Day_Of_Week = i % 2 == 0 ? "Tuesday" : "Thursday",
                        Start_Time = new TimeSpan(9, 0, 0),
                        End_Time = new TimeSpan(11, 0, 0)
                    });
                }

                db.JobShifts.AddRange(shifts);
                await db.SaveChangesAsync();

                var controller = CreateStudentController(db, stuUserId);

                var sw = Stopwatch.StartNew();
                var actionResult = await controller.Matches();
                sw.Stop();

                Assert.That(actionResult, Is.TypeOf<ViewResult>());
                var viewResult = (ViewResult)actionResult;
                Assert.That(viewResult.Model, Is.InstanceOf<IReadOnlyList<MatchedJobItem>>());
                var matches = (IReadOnlyList<MatchedJobItem>)viewResult.Model!;

                Assert.That(matches.Count, Is.EqualTo(500));
                Assert.That(sw.Elapsed < TimeSpan.FromSeconds(3), Is.True, $"Expected < 3s, took {sw.Elapsed.TotalSeconds:F2}s.");
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }
    }
}