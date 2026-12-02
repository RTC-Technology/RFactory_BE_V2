using System;
using System.Collections.Generic;
using System.ComponentModel;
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

    public class ProductionPlanCalculationDto
    {
        /// <summary>
        /// Primary Key
        /// </summary>
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        /// <summary>
        /// Production plan ID
        /// </summary>
        public ulong ProductionPlanId { get; set; }

        /// <summary>
        /// Calculation sequence number. Formula: Previous CalculationNo + 1
        /// </summary>
        public string CalculationNo { get; set; }

        /// <summary>
        /// Calculation execution date and time
        /// </summary>
        public DateTime CalculationDate { get; set; }

        /// <summary>
        /// Status: 1-Processing, 2-Completed, 3-Failed, 4-Superseded
        /// </summary>
        public int? Status { get; set; }

        /// <summary>
        /// BOM version snapshot used in this calculation. Stores product ID, BOM ID and BOM version ID
        /// </summary>
        public string BomversionInfo { get; set; }

        /// <summary>
        /// Inventory snapshot date and time used for stock calculation
        /// </summary>
        public DateTime? InventorySnapshotDate { get; set; }

        /// <summary>
        /// Calculation note or error description
        /// </summary>
        public string Remark { get; set; }
        public ulong? CalculationGroupId { get; set; }
    }

    public class ProductionPlanFgBalanceDto
    {
        /// <summary>
        /// Primary Key
        /// </summary>
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        /// <summary>
        /// Production plan detail ID
        /// </summary>
        public ulong ProductionPlanDetailId { get; set; }

        /// <summary>
        /// Calculation history ID
        /// </summary>
        public ulong ProductionPlanCalculationId { get; set; }

        /// <summary>
        /// Warehouse ID within the production plan factory
        /// </summary>
        public ulong WarehouseId { get; set; }

        /// <summary>
        /// Finished product ID
        /// </summary>
        public ulong ProductId { get; set; }

        /// <summary>
        /// Physical stock quantity in warehouse at calculation time
        /// </summary>
        public decimal OnHandQty { get; set; }

        /// <summary>
        /// Stock quantity already reserved for other demands
        /// </summary>
        public decimal ReservedQty { get; set; }

        /// <summary>
        /// Blocked, quarantined or unavailable stock quantity
        /// </summary>
        public decimal BlockedQty { get; set; }

        /// <summary>
        /// Available stock quantity. Formula: OnHandQty - ReservedQty - BlockedQty
        /// </summary>
        public decimal AvailableQty { get; set; }

        /// <summary>
        /// Finished goods quantity allocated from this warehouse to the production plan
        /// </summary>
        public decimal AllocatedQty { get; set; }
    }

    public class ProductionPlanMaterialDto
    {
        /// <summary>
        /// Primary Key
        /// </summary>
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong? ProductionPlanId { get; set; }

        public ulong? ProductionPlanCalculationId { get; set; }

        /// <summary>
        /// Material or purchased component product ID
        /// </summary>
        public ulong ProductId { get; set; }

        /// <summary>
        /// Standard material unit ID used for quantity calculation
        /// </summary>
        public ulong UnitId { get; set; }

        /// <summary>
        /// Total material requirement from multi-level BOM explosion. Formula: SUM(RequiredQty) from production_plan_material_source
        /// </summary>
        public decimal RequiredQty { get; set; }

        /// <summary>
        /// Total stock quantity already reserved for other demands at calculation time
        /// </summary>
        public decimal ReservedQty { get; set; }

        /// <summary>
        /// Total physical material stock quantity at calculation time
        /// </summary>
        public decimal OnHandQty { get; set; }

        /// <summary>
        /// Blocked or unavailable material stock quantity
        /// </summary>
        public decimal BlockedQty { get; set; }

        /// <summary>
        /// Available material stock quantity. Formula: OnHandQty - ReservedQty - BlockedQty
        /// </summary>
        public decimal AvailableQty { get; set; }

        /// <summary>
        /// Expected incoming material quantity from valid open purchase orders or transfer orders. Not included in physical stock
        /// </summary>
        public decimal IncomingQty { get; set; }

        /// <summary>
        /// Material shortage quantity. Formula: MAX(0, RequiredQty - AvailableQty - IncomingQty)
        /// </summary>
        public decimal ShortageQty { get; set; }

        /// <summary>
        /// Status: 1-NotChecked, 2-Insufficient, 3-PartiallyAvailable, 4-Available, 5-Reserved, 6-PartiallyIssued, 7-FullyIssued
        /// </summary>
        public int? Status { get; set; }

        /// <summary>
        /// Material requirement note
        /// </summary>
        public string Remark { get; set; }

        /// <summary>
        /// Groups material requirements from multiple selected production plans
        /// </summary>
        public ulong? CalculationGroupId { get; set; }
    }

    public class ProductionPlanMaterialBalanceDto
    {
        /// <summary>
        /// Primary Key
        /// </summary>
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        /// <summary>
        /// Production plan material requirement ID
        /// </summary>
        public ulong ProductionPlanMaterialId { get; set; }

        public ulong? ProductionPlanCalculationId { get; set; }

        /// <summary>
        /// Warehouse ID within the production plan factory
        /// </summary>
        public ulong WarehouseId { get; set; }

        /// <summary>
        /// Material product ID
        /// </summary>
        public ulong ProductId { get; set; }

        /// <summary>
        /// Physical material stock quantity in warehouse at calculation time
        /// </summary>
        public decimal OnHandQty { get; set; }

        /// <summary>
        /// Material stock quantity already reserved for other demands
        /// </summary>
        public decimal ReservedQty { get; set; }

        /// <summary>
        /// Blocked or unavailable material stock quantity
        /// </summary>
        public decimal BlockedQty { get; set; }

        /// <summary>
        /// Available material stock quantity. Formula: OnHandQty - ReservedQty - BlockedQty
        /// </summary>
        public decimal AvailableQty { get; set; }

        /// <summary>
        /// Expected incoming material quantity allocated or expected from this warehouse supply source
        /// </summary>
        public decimal IncomingQty { get; set; }

        /// <summary>
        /// Material quantity allocated from this warehouse to the production plan
        /// </summary>
        public decimal AllocatedQty { get; set; }

        /// <summary>
        /// Remaining shortage quantity after allocation. Formula: MAX(0, WarehouseRequiredQty - AllocatedQty - IncomingQty)
        /// </summary>
        public decimal ShortageQty { get; set; }
    }

    public class ProductionPlanMaterialSourceDto
    {
        /// <summary>
        /// Primary Key
        /// </summary>
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        /// <summary>
        /// Aggregated production plan material ID
        /// </summary>
        public ulong? ProductionPlanMaterialId { get; set; }

        /// <summary>
        /// Root production plan detail ID
        /// </summary>
        public ulong? ProductionPlanDetailId { get; set; }

        public long? ProductionPlanCalculationId { get; set; }

        /// <summary>
        /// Bill of Materials ID
        /// </summary>
        public ulong Bomid { get; set; }

        /// <summary>
        /// Bill of Materials version used for calculation
        /// </summary>
        public string Bomversion { get; set; }

        /// <summary>
        /// Bill of Materials detail ID
        /// </summary>
        public ulong BomdetailId { get; set; }

        /// <summary>
        /// Parent product or semi-finished product ID in BOM
        /// </summary>
        public ulong ParentProductId { get; set; }

        /// <summary>
        /// Component material or semi-finished product ID
        /// </summary>
        public ulong ProductId { get; set; }

        /// <summary>
        /// Parent BOM explosion source ID. NULL means the first BOM level
        /// </summary>
        public ulong? ParentSourceId { get; set; }

        /// <summary>
        /// BOM explosion level: 1-First level, 2-Second level, etc.
        /// </summary>
        public int Level { get; set; }

        /// <summary>
        /// BOM explosion path. Example: SP-A/BTP-A/NVL-01
        /// </summary>
        public string Path { get; set; }

        /// <summary>
        /// Component quantity required per parent product according to BOM
        /// </summary>
        public decimal QtyPer { get; set; }

        /// <summary>
        /// Scrap rate as decimal ratio. Example: 0.020000 means 2 percent
        /// </summary>
        public decimal ScrapRate { get; set; }

        /// <summary>
        /// Calculated component requirement. Formula: ParentRequiredQty * QtyPer * (1 + ScrapRate), after unit conversion
        /// </summary>
        public decimal RequiredQty { get; set; }

        /// <summary>
        /// Component unit ID
        /// </summary>
        public ulong UnitId { get; set; }

        public decimal? FixedScrapQty { get; set; }

        public decimal? ParentRequiredQty { get; set; }
    }

    public partial class ProductionPlanMaterialReservationDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public string ReservationNo { get; set; }

        public ulong CalculationGroupId { get; set; }

        public DateTime ReservationDate { get; set; }

        /// <summary>
        /// 1: Draft; 
        /// 2: PartiallyReserved; 
        /// 3: Reserved; 
        /// 4: PartiallyReleased; 5: Released; 6: Cancelled
        /// </summary>
        public int Status { get; set; }

        public string Remark { get; set; }

        public decimal TotalRequestedQty { get; set; }
        public decimal TotalReservedQty { get; set; }
        public decimal TotalReleasedQty { get; set; }

        public List<ProductionPlanMaterialReservationDetailDto> Details { get; set; } = new();
    }

    public partial class ProductionPlanMaterialReservationDetailDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        public ulong ProductionPlanMaterialReservationId { get; set; }

        public ulong ProductionPlanMaterialId { get; set; }

        public ulong? InventoryReservationId { get; set; }

        public ulong InventoryLotId { get; set; }

        public ulong WarehouseId { get; set; }

        public ulong ProductId { get; set; }

        public decimal RequestedQty { get; set; }

        public decimal ReservedQty { get; set; }

        public decimal ReleasedQty { get; set; }

        public decimal ActiveReservedQty => Math.Max(0, ReservedQty - ReleasedQty);

        /// <summary>
        /// 1: Reserved
        /// ; 2: PartiallyReleased; 3: Released: 
        /// 4: Cancelled
        /// </summary>
        public int Status { get; set; }

        public string Remark { get; set; }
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

    public class ProductionPlanCalculationRequest
    {
        public ulong Id { get; set; }
        public ulong ProductionPlanId { get; set; }
        public string? CalculationNo { get; set; }
        public DateTime CalculationDate { get; set; }
        public int? Status { get; set; }
        public string? BomversionInfo { get; set; }
        public DateTime? InventorySnapshotDate { get; set; }
        public string? Remark { get; set; }
        public ulong? CalculationGroupId { get; set; }
    }

    public partial class ProductionPlanFgBalanceRequest
    {
        public ulong Id { get; set; }
        public ulong ProductionPlanDetailId { get; set; }
        public ulong ProductionPlanCalculationId { get; set; }
        public ulong WarehouseId { get; set; }
        public ulong ProductId { get; set; }
        public decimal OnHandQty { get; set; }
        public decimal ReservedQty { get; set; }
        public decimal BlockedQty { get; set; }
        public decimal AvailableQty { get; set; }
        public decimal AllocatedQty { get; set; }
    }

    public class ProductionPlanMaterialRequest
    {
        public ulong Id { get; set; }
        public ulong? ProductionPlanId { get; set; }
        public ulong? ProductionPlanCalculationId { get; set; }
        public ulong ProductId { get; set; }
        public ulong UnitId { get; set; }
        public decimal RequiredQty { get; set; }
        public decimal ReservedQty { get; set; }
        public decimal OnHandQty { get; set; }
        public decimal BlockedQty { get; set; }
        public decimal AvailableQty { get; set; }
        public decimal IncomingQty { get; set; }
        public decimal ShortageQty { get; set; }
        public int? Status { get; set; }
        public string? Remark { get; set; }
        public ulong? CalculationGroupId { get; set; }
    }

    public class ProductionPlanMaterialBalanceRequest
    {
        public ulong Id { get; set; }
        public ulong ProductionPlanMaterialId { get; set; }
        public ulong? ProductionPlanCalculationId { get; set; }
        public ulong WarehouseId { get; set; }
        public ulong ProductId { get; set; }
        public decimal OnHandQty { get; set; }
        public decimal ReservedQty { get; set; }
        public decimal BlockedQty { get; set; }
        public decimal AvailableQty { get; set; }
        public decimal IncomingQty { get; set; }
        public decimal AllocatedQty { get; set; }
        public decimal ShortageQty { get; set; }
    }

    public class ProductionPlanMaterialSourceRequest
    {
        public ulong Id { get; set; }
        public ulong? ProductionPlanMaterialId { get; set; }
        public ulong? ProductionPlanDetailId { get; set; }

        public long? ProductionPlanCalculationId { get; set; }
        public ulong Bomid { get; set; }
        public string Bomversion { get; set; }
        public ulong BomdetailId { get; set; }
        public ulong ParentProductId { get; set; }
        public ulong ProductId { get; set; }
        public ulong? ParentSourceId { get; set; }
        public int Level { get; set; }
        public string Path { get; set; }
        public decimal QtyPer { get; set; }
        public decimal ScrapRate { get; set; }
        public decimal RequiredQty { get; set; }
        public ulong UnitId { get; set; }
        public decimal? FixedScrapQty { get; set; }
        public decimal? ParentRequiredQty { get; set; }
    }

    public partial class ProductionPlanMaterialReservationRequest
    {

        public string? ReservationNo { get; set; }

        public ulong CalculationGroupId { get; set; }

        public DateTime? ReservationDate { get; set; }
        public int? Status { get; set; }

        public string? Remark { get; set; }
        public List<ProductionPlanMaterialReservationDetailRequest>? ProductionPlanMaterialReservationDetails { get; set; }
    }

    public partial class ProductionPlanMaterialReservationDetailRequest
    {
        public ulong Id { get; set; }

        public ulong ProductionPlanMaterialReservationId { get; set; }

        public ulong ProductionPlanMaterialId { get; set; }

        public ulong? InventoryReservationId { get; set; }

        public ulong InventoryLotId { get; set; }

        public ulong WarehouseId { get; set; }

        public ulong ProductId { get; set; }

        public decimal RequestedQty { get; set; }

        public decimal ReservedQty { get; set; }

        public decimal ReleasedQty { get; set; }
        public int Status { get; set; }

        public string? Remark { get; set; }
    }
    #endregion

    #region ENUM
    public enum CalculationStatus
    {
        Processing = 1,
        Completed = 2,
        Failed = 3,
        Superseded = 4
    }
    public enum ProductionPlanStatus
    {
        Draft = 1,
        Calculating = 2,
        Calculated = 3,
        PendingApproval = 4,
        Approved = 5,
        InProgress = 6,
        PartiallyCompleted = 7,
        Completed = 8,
        Cancelled = 9
    }

    public enum ProductionPlanMaterialStatus
    {
        NotChecked = 1,
        Insufficient = 2,
        PartiallyAvailable = 3,
        Available = 4,
        Reserved = 5,
        PartiallyIssued = 6,
        FullyIssued = 7
    }

    public enum ProductionPlanMaterialReservationStatus
    {
        Draft = 1,
        PartiallyReserved = 2,
        Reserved = 3,
        PartiallyReleased = 4,
        Released = 5,
        Cancelled = 6
    }

    public enum ProductionPlanMaterialReservationDetailStatus
    {
        Reserved = 1,
        PartiallyReleased = 2,
        Released = 3,
        Cancelled = 4
    }
    #endregion

    #region Extend class

    public class ProductionPlanMaterialSourceDraft
    {
        public string NodeKey { get; set; } = Guid.NewGuid().ToString("N");

        public string? ParentNodeKey { get; set; }

        public ulong ProductionPlanDetailId { get; set; }

        public ulong ProductionPlanCalculationId { get; set; }

        public ulong BomId { get; set; }

        public string? BomVersion { get; set; }

        public ulong BomDetailId { get; set; }

        public ulong ParentProductId { get; set; }

        public ulong ProductId { get; set; }

        public int Level { get; set; }

        public string? Path { get; set; }

        public decimal QtyPer { get; set; }

        public decimal ScrapRate { get; set; }

        public decimal RequiredQty { get; set; }

        public ulong UnitId { get; set; }

        public decimal FixedScrapQty { get; set; }

        public decimal ParentRequiredQty { get; set; }
    }

    public class ProductionPlanMaterialAllocationDto
    {
        public ulong ProductId { get; set; }

        public ulong UnitId { get; set; }

        public ulong WarehouseId { get; set; }

        public decimal OnHandQty { get; set; }

        public decimal ReservedQty { get; set; }

        public decimal BlockedQty { get; set; }

        public decimal AvailableQty { get; set; }

        public decimal IncomingQty { get; set; }

        public decimal AllocatedQty { get; set; }
    }

    public class ProductionPlanInventoryBalanceDto
    {
        public ulong ProductId { get; set; }
        public ulong UnitId { get; set; }
        public ulong WarehouseId { get; set; }
        public ulong InventoryLotId { get; set; }

        public decimal OnHandQty { get; set; }
        public decimal ReservedQty { get; set; }
        public decimal BlockedQty { get; set; }
        public decimal AvailableQty { get; set; }
        public decimal IncomingQty { get; set; }
    }

    public class ProductionPlanCalculationItem
    {
        public ProductionPlanDto Plan { get; set; }

        public ProductionPlanCalculationDto Calculation { get; set; }

        public List<ProductionPlanDetailDto> Details { get; set; }
    }

    public class BomDefinitionDto
    {
        public ulong BomId { get; set; }

        public string? Version { get; set; }

        public ulong ProductId { get; set; }

        public List<BomDefinitionDetailDto> Details { get; set; } = new();
    }

    public class BomDefinitionDetailDto
    {
        public ulong BomDetailId { get; set; }

        public ulong ProductId { get; set; }

        public decimal Quantity { get; set; }

        public decimal ScrapRate { get; set; }

        public decimal FixedScrapQty { get; set; }

        public ulong UnitId { get; set; }
    }

    public class BomExplosionNode
    {
        public string NodeKey { get; set; } = Guid.NewGuid().ToString("N");

        public string? ParentNodeKey { get; set; }

        public ulong BomId { get; set; }

        public string? BomVersion { get; set; }

        public ulong BomDetailId { get; set; }

        public ulong ParentProductId { get; set; }

        public ulong ProductId { get; set; }

        public int Level { get; set; }

        public string Path { get; set; } = string.Empty;

        public decimal QtyPer { get; set; }

        public decimal ScrapRate { get; set; }

        public decimal FixedScrapQty { get; set; }

        public decimal ParentRequiredQty { get; set; }

        // Nhu cầu gộp trước khi trừ tồn kho.
        public decimal RequiredQty { get; set; }

        // Số lượng còn thiếu cần bung BOM cấp dưới.
        public decimal QtyToExplode { get; set; }

        public ulong UnitId { get; set; }

        public bool HasBom { get; set; }
    }

    public class InventoryAvailableLotDto
    {
        public ulong InventoryLotId { get; set; }

        public ulong ProductId { get; set; }
        public ulong WarehouseId { get; set; }

        public decimal OnHandQty { get; set; }
        public decimal ReservedQty { get; set; }
        public decimal BlockedQty { get; set; }

        public decimal AvailableQty => Math.Max(0, OnHandQty - ReservedQty - BlockedQty);
    }
    #endregion
}
