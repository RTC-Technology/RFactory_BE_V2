using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.Production.DTOs
{
    public class ProductionTaskDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        /// <summary>
        /// Production task number
        /// </summary>
        public string TaskNo { get; set; }

        public ulong ProductionScheduleId { get; set; }

        public ulong ProductionScheduleDetailId { get; set; }

        public ulong ProductionOrderId { get; set; }

        public ulong ProductionOrderOperationId { get; set; }

        public ulong RoutingOperationId { get; set; }

        public ulong FactoryId { get; set; }

        public ulong? WorkshopId { get; set; }

        public ulong MachineId { get; set; }

        /// <summary>
        /// Assigned production team
        /// </summary>
        public ulong? ProductionTeamId { get; set; }

        public decimal PlannedQuantity { get; set; }

        public decimal StartedQuantity { get; set; }

        public decimal GoodQuantity { get; set; }

        public decimal DefectQuantity { get; set; }

        public decimal ReworkQuantity { get; set; }

        public DateTime? PlannedStartDate { get; set; }

        public DateTime? PlannedEndDate { get; set; }

        public DateTime? ActualStartDate { get; set; }

        public DateTime? ActualEndDate { get; set; }

        /// <summary>
        /// Priority: 1-Urgent, 2-High, 3-Normal, 4-Low
        /// </summary>
        public int Priority { get; set; }

        /// <summary>
        /// 1=Draft, 2=Unassigned, 3=Assigned, 4=Ready, 5=InProgress, 6=Paused, 7=Completed, 8=Cancelled
        /// </summary>
        public int Status { get; set; }

        public string Description { get; set; }

        public string Remark { get; set; }
    }

    public class ProductionTaskAssignmentDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong ProductionTaskId { get; set; }

        /// <summary>
        /// Assigned employee
        /// </summary>
        public ulong EmployeeId { get; set; }

        /// <summary>
        /// 1=Operator, 2=Leader, 3=Supervisor
        /// </summary>
        public int RoleType { get; set; }

        public decimal PlannedQuantity { get; set; }

        public decimal ActualGoodQuantity { get; set; }

        public decimal ActualDefectQuantity { get; set; }

        public DateTime? AssignedDate { get; set; }

        /// <summary>
        /// 1=Assigned, 2=Accepted, 3=Rejected, 4=Completed, 5=Cancelled
        /// </summary>
        public int Status { get; set; }

        public string Remark { get; set; }
    }

    public class ProductionTaskExecutionDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong ProductionTaskId { get; set; }

        public ulong? EmployeeId { get; set; }

        /// <summary>
        /// 1=Start, 2=Pause, 3=Resume, 4=Complete, 5=Cancel
        /// </summary>
        public int ActionType { get; set; }

        public DateTime ActionDate { get; set; }

        public string Reason { get; set; }

        public string Remark { get; set; }
    }

    public class ProductionTaskResultDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong ProductionTaskId { get; set; }

        public ulong? ProductionTaskAssignmentId { get; set; }

        public ulong? EmployeeId { get; set; }

        public DateTime ReportDate { get; set; }

        public decimal GoodQuantity { get; set; }

        public decimal DefectQuantity { get; set; }

        public decimal ReworkQuantity { get; set; }

        public string Remark { get; set; }
    }


    public class ProductionTaskRequest
    {
        
        public string TaskNo { get; set; }

        public ulong ProductionScheduleId { get; set; }

        public ulong ProductionScheduleDetailId { get; set; }

        public ulong ProductionOrderId { get; set; }

        public ulong ProductionOrderOperationId { get; set; }

        public ulong RoutingOperationId { get; set; }

        public ulong FactoryId { get; set; }

        public ulong? WorkshopId { get; set; }

        public ulong MachineId { get; set; }

        /// <summary>
        /// Assigned production team
        /// </summary>
        public ulong? ProductionTeamId { get; set; }

        public decimal PlannedQuantity { get; set; }

        public decimal StartedQuantity { get; set; }

        public decimal GoodQuantity { get; set; }

        public decimal DefectQuantity { get; set; }

        public decimal ReworkQuantity { get; set; }

        public DateTime? PlannedStartDate { get; set; }

        public DateTime? PlannedEndDate { get; set; }

        public DateTime? ActualStartDate { get; set; }

        public DateTime? ActualEndDate { get; set; }

        /// <summary>
        /// Priority: 1-Urgent, 2-High, 3-Normal, 4-Low
        /// </summary>
        public int Priority { get; set; }

        /// <summary>
        /// 1=Draft, 2=Unassigned, 3=Assigned, 4=Ready, 5=InProgress, 6=Paused, 7=Completed, 8=Cancelled
        /// </summary>
        public int Status { get; set; }

        public string? Description { get; set; }

        public string? Remark { get; set; }
        public List<ProductionTaskAssignmentRequest>? ProductionTaskAssignments { get; set; }
        public List<ProductionTaskExecutionRequest>? ProductionTaskExecutions { get; set; }
        public List<ProductionTaskResultRequest>? ProductionTaskResults { get; set; }
    }

    public class ProductionTaskAssignmentRequest
    {
        public ulong Id { get; set; }

        public ulong ProductionTaskId { get; set; }

        /// <summary>
        /// Assigned employee
        /// </summary>
        public ulong EmployeeId { get; set; }

        /// <summary>
        /// 1=Operator, 2=Leader, 3=Supervisor
        /// </summary>
        public int RoleType { get; set; }

        public decimal PlannedQuantity { get; set; }

        public decimal ActualGoodQuantity { get; set; }

        public decimal ActualDefectQuantity { get; set; }

        public DateTime? AssignedDate { get; set; }

        /// <summary>
        /// 1=Assigned, 2=Accepted, 3=Rejected, 4=Completed, 5=Cancelled
        /// </summary>
        public int Status { get; set; }

        public string? Remark { get; set; }
    }

    public class ProductionTaskExecutionRequest
    {
        public ulong Id { get; set; }

        public ulong ProductionTaskId { get; set; }

        public ulong? EmployeeId { get; set; }

        /// <summary>
        /// 1=Start, 2=Pause, 3=Resume, 4=Complete, 5=Cancel
        /// </summary>
        public int ActionType { get; set; }

        public DateTime ActionDate { get; set; }

        public string? Reason { get; set; }

        public string? Remark { get; set; }
    }

    public class ProductionTaskResultRequest
    {
        public ulong Id { get; set; }

        public ulong ProductionTaskId { get; set; }

        public ulong? ProductionTaskAssignmentId { get; set; }

        public ulong? EmployeeId { get; set; }

        public DateTime ReportDate { get; set; }

        public decimal GoodQuantity { get; set; }

        public decimal DefectQuantity { get; set; }

        public decimal ReworkQuantity { get; set; }

        public string? Remark { get; set; }
    }
}
