using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.Production.DTOs
{
    public class ProductionScheduleDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public string Code { get; set; }

        public string Name { get; set; }

        public ulong FactoryId { get; set; }

        public DateTime FromDate { get; set; }

        public DateTime ToDate { get; set; }

        /// <summary>
        /// 1=Draft, 2=Published, 3=InProgress, 4=Completed, 5=Cancelled
        /// </summary>
        public int Status { get; set; }

        public DateTime? PublishedDate { get; set; }

        public ulong? PublishedBy { get; set; }

        public string Description { get; set; }
    }

    public class ProductionScheduleDetailDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong ProductionScheduleId { get; set; }

        public ulong ProductionOrderId { get; set; }

        public ulong ProductionOrderOperationId { get; set; }

        public ulong RoutingOperationId { get; set; }

        public int Sequence { get; set; }

        public ulong FactoryId { get; set; }

        public ulong MachineId { get; set; }

        public decimal PlannedQuantity { get; set; }

        public decimal CompletedQuantity { get; set; }

        public decimal SetupTime { get; set; }

        public decimal ProductionTime { get; set; }

        public DateTime PlannedStart { get; set; }

        public DateTime PlannedEnd { get; set; }

        public DateTime? ActualStart { get; set; }

        public DateTime? ActualEnd { get; set; }

        /// <summary>
        /// Priority: 1-Urgent, 2-High, 3-Normal, 4-Low
        /// </summary>
        public int Priority { get; set; }

        /// <summary>
        /// 1=Scheduled, 2=Ready, 3=InProgress, 4=Completed, 5=Paused, 6=Cancelled
        /// </summary>
        public int Status { get; set; }

        public bool IsLocked { get; set; }
    }

    public class ProductionScheduleChangeLogDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong ProductionScheduleId { get; set; }

        public ulong ProductionScheduleDetailId { get; set; }

        /// <summary>
        /// 1=Create, 2=Update, 3=Cancel, 4=Reschedule
        /// </summary>
        public byte ChangeType { get; set; }

        public ulong? OldMachineId { get; set; }

        public ulong? NewMachineId { get; set; }

        public DateTime? OldPlannedStart { get; set; }

        public DateTime? NewPlannedStart { get; set; }

        public DateTime? OldPlannedEnd { get; set; }

        public DateTime? NewPlannedEnd { get; set; }

        public decimal? OldQuantity { get; set; }

        public decimal? NewQuantity { get; set; }

        public string Reason { get; set; }
    }

    public class ProductionScheduleRequest
    {
        public string Code { get; set; }

        public string Name { get; set; }

        public ulong FactoryId { get; set; }

        public DateTime FromDate { get; set; }

        public DateTime ToDate { get; set; }

        /// <summary>
        /// 1=Draft, 2=Published, 3=InProgress, 4=Completed, 5=Cancelled
        /// </summary>
        public int Status { get; set; }

        public DateTime? PublishedDate { get; set; }

        public ulong? PublishedBy { get; set; }

        public string? Description { get; set; }
        public List<ProductionScheduleDetailRequest>? ProductionScheduleDetails { get; set; }
    }

    public class ProductionScheduleDetailRequest
    {
        public ulong Id { get; set; }

        public ulong ProductionScheduleId { get; set; }

        public ulong ProductionOrderId { get; set; }

        public ulong ProductionOrderOperationId { get; set; }

        public ulong RoutingOperationId { get; set; }

        public int Sequence { get; set; }

        public ulong FactoryId { get; set; }

        public ulong MachineId { get; set; }

        public decimal PlannedQuantity { get; set; }

        public decimal CompletedQuantity { get; set; }

        public decimal SetupTime { get; set; }

        public decimal ProductionTime { get; set; }

        public DateTime PlannedStart { get; set; }

        public DateTime PlannedEnd { get; set; }

        public DateTime? ActualStart { get; set; }

        public DateTime? ActualEnd { get; set; }

        /// <summary>
        /// Priority: 1-Urgent, 2-High, 3-Normal, 4-Low
        /// </summary>
        public int Priority { get; set; }

        /// <summary>
        /// 1=Scheduled, 2=Ready, 3=InProgress, 4=Completed, 5=Paused, 6=Cancelled
        /// </summary>
        public int Status { get; set; }

        public bool IsLocked { get; set; }
    }

    public class ProductionScheduleChangeLogRequest
    {
        public ulong Id { get; set; }

        public ulong ProductionScheduleId { get; set; }

        public ulong ProductionScheduleDetailId { get; set; }

        /// <summary>
        /// 1=Create, 2=Update, 3=Cancel, 4=Reschedule
        /// </summary>
        public byte ChangeType { get; set; }

        public ulong? OldMachineId { get; set; }

        public ulong? NewMachineId { get; set; }

        public DateTime? OldPlannedStart { get; set; }

        public DateTime? NewPlannedStart { get; set; }

        public DateTime? OldPlannedEnd { get; set; }

        public DateTime? NewPlannedEnd { get; set; }

        public decimal? OldQuantity { get; set; }

        public decimal? NewQuantity { get; set; }

        public string Reason { get; set; }
    }
}
