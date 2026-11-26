using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.Production.DTOs
{

    #region Dto
    public class ProductionPlanDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string? UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        /// <summary>
        /// Production plan number
        /// </summary>
        public string? PlanNo { get; set; }

        /// <summary>
        /// Production plan name
        /// </summary>
        public string? PlanName { get; set; }

        /// <summary>
        /// Plan type: 1-MTO, 2-MTS, 3-MIXED, 4-INTERNAL
        /// </summary>
        public int? PlanType { get; set; }

        /// <summary>
        /// Factory ID
        /// </summary>
        public ulong? FactoryId { get; set; }

        /// <summary>
        /// Production plan creation date
        /// </summary>
        public DateTime PlanDate { get; set; }

        /// <summary>
        /// Planned production start date
        /// </summary>
        public DateTime StartDate { get; set; }

        /// <summary>
        /// Planned production end date
        /// </summary>
        public DateTime EndDate { get; set; }

        /// <summary>
        /// Priority: 1-Urgent, 2-High, 3-Normal, 4-Low
        /// </summary>
        public int? Priority { get; set; }

        /// <summary>
        /// Status: 1-Draft, 2-Calculating, 3-Calculated, 4-PendingApproval, 5-Approved, 6-InProgress, 7-PartiallyCompleted, 8-Completed, 9-Cancelled
        /// </summary>
        public int? Status { get; set; }

        /// <summary>
        /// Finished goods status: 1-NotChecked, 2-Available, 3-PartiallyAvailable, 4-Unavailable
        /// </summary>
        public int? Fgstatus { get; set; }

        /// <summary>
        /// Material status: 1-NotCalculated, 2-Insufficient, 3-PartiallyAvailable, 4-Available, 5-Reserved, 6-PartiallyIssued, 7-FullyIssued
        /// </summary>
        public int? MaterialStatus { get; set; }

        /// <summary>
        /// Production plan description
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Production plan note
        /// </summary>
        public string? Remark { get; set; }
    }

    public class ProductionPlanDetailDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }

        /// <summary>
        /// Production plan ID
        /// </summary>
        public ulong ProductionPlanId { get; set; }

        /// <summary>
        /// Finished product ID
        /// </summary>
        public ulong ProductId { get; set; }

        /// <summary>
        /// Product unit ID
        /// </summary>
        public ulong UnitId { get; set; }

        /// <summary>
        /// Total demand quantity. Formula: SUM(AllocatedQty) from production_plan_demand
        /// </summary>
        public decimal? GrossDemandQty { get; set; }

        /// <summary>
        /// Total physical stock quantity at calculation time
        /// </summary>
        public decimal? OnHandQty { get; set; }

        /// <summary>
        /// Total reserved stock quantity at calculation time
        /// </summary>
        public decimal? ReservedQty { get; set; }

        /// <summary>
        /// Total blocked or unavailable stock quantity
        /// </summary>
        public decimal? BlockedQty { get; set; }

        /// <summary>
        /// Available stock quantity. Formula: OnHandQty - ReservedQty - BlockedQty
        /// </summary>
        public decimal? AvailableQty { get; set; }

        /// <summary>
        /// Finished goods quantity allocated to this plan
        /// </summary>
        public decimal? AllocatedFgqty { get; set; }

        /// <summary>
        /// Net production quantity. Formula: MAX(0, GrossDemandQty - AllocatedFGQty)
        /// </summary>
        public decimal? PlannedQty { get; set; }

        /// <summary>
        /// Total quantity released to production orders
        /// </summary>
        public decimal? ReleasedQty { get; set; }

        /// <summary>
        /// Total actual produced quantity from production orders
        /// </summary>
        public decimal? ProducedQty { get; set; }

        /// <summary>
        /// Remaining quantity to release. Formula: PlannedQty - ReleasedQty
        /// </summary>
        public decimal? RemainingQty { get; set; }

        /// <summary>
        /// Planned production start date for this product
        /// </summary>
        public DateTime? StartDate { get; set; }

        /// <summary>
        /// Planned production completion date for this product
        /// </summary>
        public DateTime? EndDate { get; set; }

        /// <summary>
        /// Status: 1-Pending, 2-Ready, 3-PartiallyReleased, 4-FullyReleased, 5-InProgress, 6-PartiallyCompleted, 7-Completed, 8-Cancelled
        /// </summary>
        public int? Status { get; set; }

        /// <summary>
        /// Production plan detail note
        /// </summary>
        public string? Remark { get; set; }
    }

    public class ProductionPlanDemandDto
    {
        /// <summary>
        /// Primary Key
        /// </summary>
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }

        /// <summary>
        /// Production plan detail ID
        /// </summary>
        public ulong ProductionPlanDetailId { get; set; }

        /// <summary>
        /// Demand source type: 1-ProductionRequest, 2-SalesOrder, 3-MTS, 4-Internal
        /// </summary>
        public int? DemandSourceType { get; set; }

        /// <summary>
        /// Source document ID. Example: ProductionRequestId or SalesOrderId
        /// </summary>
        public ulong? DemandSourceId { get; set; }

        /// <summary>
        /// Source document detail ID
        /// </summary>
        public ulong? DemandSourceDetailId { get; set; }

        public long? ProductId { get; set; }

        /// <summary>
        /// Source document number or internal demand reference
        /// </summary>
        public string? DemandNo { get; set; }

        /// <summary>
        /// Original demand quantity represented by this allocation
        /// </summary>
        public decimal DemandQty { get; set; }

        /// <summary>
        /// Quantity allocated to this production plan. Must not exceed unallocated source demand
        /// </summary>
        public decimal AllocatedQty { get; set; }

        /// <summary>
        /// Demand allocation note
        /// </summary>
        public string? Remark { get; set; }
    }

    #endregion

    #region Request
    public class ProductionPlanRequest
    {
        public string PlanNo { get; set; }
        public string PlanName { get; set; }
        public int? PlanType { get; set; }
        public ulong? FactoryId { get; set; }
        public DateTime PlanDate { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int? Priority { get; set; }
        public int? Status { get; set; }
        public int? Fgstatus { get; set; }
        public int? MaterialStatus { get; set; }
        public string? Description { get; set; }
        public string? Remark { get; set; }
        public List<ProductionPlanDetailRequest>? ProductionPlanDetails { get; set; }
    }

    public class ProductionPlanDetailRequest
    {
        public ulong Id { get; set; }
        public ulong ProductionPlanId { get; set; }
        public ulong ProductId { get; set; }
        public ulong UnitId { get; set; }
        public decimal? GrossDemandQty { get; set; }
        public decimal? OnHandQty { get; set; }
        public decimal? ReservedQty { get; set; }
        public decimal? BlockedQty { get; set; }
        public decimal? AvailableQty { get; set; }
        public decimal? AllocatedFgqty { get; set; }
        public decimal? PlannedQty { get; set; }
        public decimal? ReleasedQty { get; set; }
        public decimal? ProducedQty { get; set; }
        public decimal? RemainingQty { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int? Status { get; set; }
        public string? Remark { get; set; }
        public List<ProductionPlanDemandRequest>? ProductionPlanDemands { get; set; }
    }

    public class ProductionPlanDemandRequest
    {
        public ulong Id { get; set; }
        public ulong ProductionPlanDetailId { get; set; }
        public int? DemandSourceType { get; set; }
        public ulong? DemandSourceId { get; set; }
        public ulong? DemandSourceDetailId { get; set; }
        public long? ProductId { get; set; }
        public string? DemandNo { get; set; }
        public decimal DemandQty { get; set; }
        public decimal AllocatedQty { get; set; }
        public string? Remark { get; set; }
    }
    #endregion
}
