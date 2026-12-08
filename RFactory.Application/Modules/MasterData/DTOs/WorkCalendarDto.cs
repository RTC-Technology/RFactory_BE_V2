using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.MasterData.DTOs
{

    #region Dtos
    public class WorkCalendarDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public string CalendarCode { get; set; }

        public string CalendarName { get; set; }

        public DateTime? CalendarDate { get; set; }

        public DateTime EffectiveFrom { get; set; }

        public DateTime? EffectiveTo { get; set; }

        public string? Description { get; set; }

        /// <summary>
        /// 1=Draft, 2=Active, 3=Inactive
        /// </summary>
        public int Status { get; set; }
    }

    public class WorkCalendarShiftDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong WorkCalendarId { get; set; }

        public ulong ShiftId { get; set; }

        /// <summary>
        /// 1=Monday, 2=Tuesday,...,7=Sunday
        /// </summary>
        public int DayOfWeek { get; set; }
    }

    public class WorkCalendarExceptionDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong WorkCalendarId { get; set; }

        public DateTime ExceptionDate { get; set; }

        public string ExceptionName { get; set; }

        /// <summary>
        /// 1=Holiday, 2=CompensatoryDay, 3=SpecialWorkingDay
        /// </summary>
        public int ExceptionType { get; set; }

        public bool IsWorking { get; set; }

        public string? Description { get; set; }
    }

    public class WorkCalendarExceptionShiftDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong ExceptionId { get; set; }

        public ulong ShiftId { get; set; }
    }

    public class WorkCalendarAssignmentDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong WorkCalendarId { get; set; }

        /// <summary>
        /// 1=Factory, 2=Workshop, 3=WorkCenter
        /// </summary>
        public int ObjectType { get; set; }

        public ulong ObjectId { get; set; }

        public DateTime EffectiveFrom { get; set; }

        public DateTime? EffectiveTo { get; set; }
    }
    #endregion

    #region Requests
    public class WorkCalendarRequest
    {
        public string CalendarCode { get; set; }

        public string CalendarName { get; set; }

        public DateTime? CalendarDate { get; set; }

        public DateTime EffectiveFrom { get; set; }

        public DateTime? EffectiveTo { get; set; }

        public string? Description { get; set; }

        /// <summary>
        /// 1=Draft, 2=Active, 3=Inactive
        /// </summary>
        public int Status { get; set; }

        public List<WorkCalendarShiftRequest>? WorkCalendarShifts { get; set; }
        public List<WorkCalendarExceptionRequest>? WorkCalendarExceptions { get; set; }
        public List<WorkCalendarAssignmentRequest>? WorkCalendarAssignments { get; set; }
    }

    public class WorkCalendarShiftRequest
    {
        public ulong Id { get; set; }
        public ulong WorkCalendarId { get; set; }

        public ulong ShiftId { get; set; }

        /// <summary>
        /// 1=Monday, 2=Tuesday,...,7=Sunday
        /// </summary>
        public int DayOfWeek { get; set; }
    }

    public class WorkCalendarExceptionRequest
    {
        public ulong Id { get; set; }

        public ulong WorkCalendarId { get; set; }
        public DateTime ExceptionDate { get; set; }

        public string ExceptionName { get; set; }

        /// <summary>
        /// 1=Holiday, 2=CompensatoryDay, 3=SpecialWorkingDay
        /// </summary>
        public int ExceptionType { get; set; }

        public bool IsWorking { get; set; }

        public string? Description { get; set; }
    }

    public class WorkCalendarExceptionShiftRequest
    {
        public ulong Id { get; set; }
        public ulong ExceptionId { get; set; }

        public ulong ShiftId { get; set; }
    }

    public class WorkCalendarAssignmentRequest
    {
        public ulong Id { get; set; }

        public ulong WorkCalendarId { get; set; }

        /// <summary>
        /// 1=Factory, 2=Workshop, 3=WorkCenter
        /// </summary>
        public int ObjectType { get; set; }

        public ulong ObjectId { get; set; }

        public DateTime EffectiveFrom { get; set; }

        public DateTime? EffectiveTo { get; set; }
    }

    #endregion

    #region Enum
    public enum WORK_CALENDAR_STATUS_ENUM
    {
        DRAFT = 1,
        ACTIVE = 2,
        INACTIVE = 3
    }

    public enum WORK_CALENDAR_DAY_OF_WEEK_ENUM
    {
        MONDAY = 1,
        TUESDAY = 2,
        WEDNESDAY = 3,
        THURSDAY = 4,
        FRIDAY = 5,
        SATURDAY = 6,
        SUNDAY = 7
    }

    public enum WORK_CALENDAR_EXCEPTION_TYPE_ENUM
    {
        HOLIDAY = 1,
        COMPENSATORY_DAY = 2,
        SPECIAL_WORKING_DAY = 3
    }

    public enum WORK_CALENDAR_OBJECT_TYPE_ENUM
    {
        FACTORY = 1,
        WORKSHOP = 2,
        WORK_CENTER = 3
    }
    #endregion
}
