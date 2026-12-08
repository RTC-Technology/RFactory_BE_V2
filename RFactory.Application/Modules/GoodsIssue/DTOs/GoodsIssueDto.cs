using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.GoodsIssue.DTOs
{
    public class GoodsIssueDto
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

        public string IssueNo { get; set; }

        /// <summary>
        /// 1=Purchase Return, 2=Production Material Issue, 3=Transfer Out, 4=Sales Issue, 5=Adjustment, 99=Other
        /// </summary>
        public int? IssueType { get; set; }

        public long? WarehouseId { get; set; }

        public string ReferenceType { get; set; }

        public long? ReferenceId { get; set; }

        public DateTime? IssueDate { get; set; }

        /// <summary>
        /// 1=Draft, 2=Submitted, 3=Approved, 4=Rejected, 5=Processing, 6=Completed, 7=Cancelled
        /// </summary>
        public int? Status { get; set; }

        public string Remark { get; set; }

        public long? ApprovedBy { get; set; }

        public DateTime? ApprovedDate { get; set; }

        public long? PostedBy { get; set; }

        public DateTime? PostedDate { get; set; }

        public long? CustomerId { get; set; }

        public bool? IsExportByCustomer { get; set; }

        /// <summary>
        /// Issue request date
        /// </summary>
        public DateTime? RequestDate { get; set; }

        /// <summary>
        /// Required material delivery date
        /// </summary>
        public DateTime? RequiredDate { get; set; }

        /// <summary>
        /// User who creates the issue request
        /// </summary>
        public long? RequestBy { get; set; }

        /// <summary>
        /// Factory requesting materials
        /// </summary>
        public long? FactoryId { get; set; }

        /// <summary>
        /// Production plan calculation group
        /// </summary>
        public ulong? CalculationGroupId { get; set; }

        /// <summary>
        /// Related production plan
        /// </summary>
        public long? ProductionPlanId { get; set; }

        /// <summary>
        /// Related production order
        /// </summary>
        public long? ProductionOrderId { get; set; }

        /// <summary>
        /// User who rejects the request
        /// </summary>
        public long? RejectedBy { get; set; }

        /// <summary>
        /// Request rejection date
        /// </summary>
        public DateTime? RejectedDate { get; set; }

        /// <summary>
        /// Reason for rejection
        /// </summary>
        public string RejectedReason { get; set; }
    }

    public class GoodsIssueDetailDto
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

        public long? GoodsIssueId { get; set; }

        public long? ProductId { get; set; }

        public long? UnitId { get; set; }

        public long? LocationId { get; set; }

        public string LotNo { get; set; }

        public string SerialNo { get; set; }

        public decimal? Quantity { get; set; }

        public decimal? UnitPrice { get; set; }

        public string Remark { get; set; }

        public int? DefaultUnitId { get; set; }

        public decimal? DefaultQuantity { get; set; }

        /// <summary>
        /// Requested issue quantity
        /// </summary>
        public decimal RequestedQty { get; set; }

        /// <summary>
        /// Approved issue quantity
        /// </summary>
        public decimal ApprovedQty { get; set; }

        /// <summary>
        /// Related inventory lot ID
        /// </summary>
        public long? InventoryLotId { get; set; }

        /// <summary>
        /// Related inventory reservation ID
        /// </summary>
        public long? InventoryReservationId { get; set; }

        /// <summary>
        /// Related production material ID
        /// </summary>
        public ulong? ProductionPlanMaterialId { get; set; }
    }

    public class GoodsIssueRequest
    {
        public string IssueNo { get; set; }
        public int? IssueType { get; set; }
        public long? WarehouseId { get; set; }
        public string? ReferenceType { get; set; }
        public long? ReferenceId { get; set; }
        public DateTime? IssueDate { get; set; }
        public int? Status { get; set; }
        public string? Remark { get; set; }
        public long? ApprovedBy { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public long? PostedBy { get; set; }
        public DateTime? PostedDate { get; set; }
        public long? CustomerId { get; set; }
        public bool? IsExportByCustomer { get; set; }
        public DateTime? RequestDate { get; set; }
        public DateTime? RequiredDate { get; set; }
        public long? RequestBy { get; set; }
        public long? FactoryId { get; set; }
        public ulong? CalculationGroupId { get; set; }
        public long? ProductionPlanId { get; set; }
        public long? ProductionOrderId { get; set; }
        public long? RejectedBy { get; set; }
        public DateTime? RejectedDate { get; set; }
        public string? RejectedReason { get; set; }
        public List<GoodsIssueDetailRequest>? GoodsIssueDetails { get; set; }
    }

    public class GoodsIssueDetailRequest
    {

        public ulong Id { get; set; }
        public long? GoodsIssueId { get; set; }
        public long? ProductId { get; set; }
        public long? UnitId { get; set; }
        public long? LocationId { get; set; }
        public string? LotNo { get; set; }
        public string? SerialNo { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? Remark { get; set; }
        public int? DefaultUnitId { get; set; }
        public decimal? DefaultQuantity { get; set; }
        public decimal RequestedQty { get; set; }
        public decimal ApprovedQty { get; set; }
        public long? InventoryLotId { get; set; }
        public long? InventoryReservationId { get; set; }
        public ulong? ProductionPlanMaterialId { get; set; }
    }

    public enum GOODS_ISSUE_STATUS_ENUM
    {
        DRAFT = 1,       // Nháp
        SUBMITTED = 2,   // Đã gửi duyệt
        APPROVED = 3,    // Đã duyệt
        REJECTED = 4,    // Từ chối
        PROCESSING = 5,  // Đang xuất kho
        COMPLETED = 6,   // Đã xuất đủ
        CANCELLED = 7    // Đã hủy
    }
}
