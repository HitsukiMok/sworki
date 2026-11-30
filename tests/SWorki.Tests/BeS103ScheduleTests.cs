using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;
using SWorki.Web.Services;
using Xunit;

namespace SWorki.Tests
{
    public class BeS103ScheduleTests
    {
        [Fact]
        public void TouchingClassBlocks_OnSameDay_AreAllowed()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 1,
                    Student_ID = 10,
                    Course_Code = "CS101",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(10, 30, 0)
                }
            };

            var touchingNext = new ClassBlockInputModel
            {
                CourseCode = "MATH101",
                DayOfWeek = "Monday",
                StartTime = new TimeSpan(10, 30, 0),
                EndTime = new TimeSpan(12, 0, 0)
            };

            var error = ClassBlockValidator.Validate(touchingNext, existing);

            Assert.Null(error);
        }

        [Fact]
        public void EqualStartAndEndTime_IsRejected()
        {
            var input = new ClassBlockInputModel
            {
                CourseCode = "PHYS101",
                DayOfWeek = "Tuesday",
                StartTime = new TimeSpan(10, 0, 0),
                EndTime = new TimeSpan(10, 0, 0)
            };

            var error = ClassBlockValidator.Validate(input, Array.Empty<ClassBlock>());

            Assert.NotNull(error);
        }

        [Fact]
        public void OverlappingClassBlock_OnSameDay_IsRejected()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 2,
                    Student_ID = 10,
                    Course_Code = "IT201",
                    Day_Of_Week = "Wednesday",
                    Start_Time = new TimeSpan(10, 30, 0),
                    End_Time = new TimeSpan(12, 0, 0)
                }
            };

            var overlapping = new ClassBlockInputModel
            {
                CourseCode = "ENG101",
                DayOfWeek = "Wednesday",
                StartTime = new TimeSpan(10, 0, 0),
                EndTime = new TimeSpan(11, 0, 0)
            };

            var error = ClassBlockValidator.Validate(overlapping, existing);

            Assert.NotNull(error);
        }

        [Fact]
        public void SameTimeOnDifferentDay_IsAllowed()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 3,
                    Student_ID = 10,
                    Course_Code = "CS102",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(10, 30, 0)
                }
            };

            var tuesdaySameTime = new ClassBlockInputModel
            {
                CourseCode = "CS102",
                DayOfWeek = "Tuesday",
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(10, 30, 0)
            };

            var error = ClassBlockValidator.Validate(tuesdaySameTime, existing);

            Assert.Null(error);
        }

        [Fact]
        public void NormalizeDay_MondayThroughSaturday_NormalizesCasing_AndRejectsSunday()
        {
            Assert.Equal("Monday", ClassBlockValidator.NormalizeDay("  monday "));
            Assert.Equal("Saturday", ClassBlockValidator.NormalizeDay("SATURDAY"));
            Assert.Null(ClassBlockValidator.NormalizeDay("Sunday"));
        }

        [Fact]
        public void ClassBlockValidator_IgnoresSelfWhenEditingBlock()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 5,
                    Student_ID = 10,
                    Course_Code = "CS101",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(10, 30, 0)
                }
            };

            var editedSameSlot = new ClassBlockInputModel
            {
                BlockId = 5,
                CourseCode = "CS101-LAB",
                DayOfWeek = "Monday",
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(10, 30, 0)
            };

            var error = ClassBlockValidator.Validate(editedSameSlot, existing, ignoreBlockId: 5);

            Assert.Null(error);
        }
    }
}
