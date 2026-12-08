using RFactory.Infrastructure.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.PurchaseOrder.DTOs
{
    public class PurchaseOrderDto
    {
        public ulong Id { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public string? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }
        public string? Pono { get; set; }
        public ulong SupplierId { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public int? Status { get; set; }
        public ulong? CurrencyId { get; set; }
        public decimal? ExchangeRate { get; set; }
        public ulong? PaymentTermId { get; set; }
        public ulong? DeliveryTermId { get; set; }
        public string? DeliveryAddress { get; set; }
        public ulong? EmployeeId { get; set; }
        public DateTime? RequestedDate { get; set; }
        public decimal? SubTotal { get; set; }
        public decimal? DiscountAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? ShippingAmount { get; set; }
        public decimal? OtherAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public string? Remark { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public string? ApprovedBy { get; set; }
        public List<PurchaseOrderDetailDto>? PurchaseOrderDetails { get; set; }
    }

    public class PurchaseOrderRequest
    {
        public string Pono { get; set; } = string.Empty;
        public ulong SupplierId { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public int? Status { get; set; }
        public ulong? CurrencyId { get; set; }
        public decimal? ExchangeRate { get; set; }
        public ulong? PaymentTermId { get; set; }
        public ulong? DeliveryTermId { get; set; }
        public string? DeliveryAddress { get; set; }
        public ulong? EmployeeId { get; set; }
        public DateTime? RequestedDate { get; set; }
        public decimal? SubTotal { get; set; }
        public decimal? DiscountAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? ShippingAmount { get; set; }
        public decimal? OtherAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public string? Remark { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public string? ApprovedBy { get; set; }
        public List<PurchaseOrderDetailRequest>? PurchaseOrderDetailRequests { get; set; }
    }

    public class PurchaseOrderDetailDto
    {
        public ulong Id { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public string? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }
        public ulong PurchaseOrderId { get; set; }
        public int Stt { get; set; }
        public ulong ProductId { get; set; }
        public ulong UnitId { get; set; }
        public DateTime? RequiredDate { get; set; }
        public decimal Quantity { get; set; }
        public decimal ReceivedQuantity { get; set; }
        public decimal RejectedQuantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public ulong? WarehouseId { get; set; }
        public string? Note { get; set; }
        public long? PurchaseRequestDetailId { get; set; }

        public List<PurchaseOrderDeliveryScheduleDto>? PurchaseOrderDeliverySchedules { get; set; }
    }

    public class PurchaseOrderDetailRequest
    {
        public ulong Id { get; set; }
        public ulong PurchaseOrderId { get; set; }
        public int Stt { get; set; }
        public ulong ProductId { get; set; }
        public ulong UnitId { get; set; }
        public DateTime? RequiredDate { get; set; }
        public decimal Quantity { get; set; }
        public decimal ReceivedQuantity { get; set; }
        public decimal RejectedQuantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public ulong? WarehouseId { get; set; }
        public string? Note { get; set; }
        public long? PurchaseRequestDetailId { get; set; }
        public List<PurchaseOrderDeliveryScheduleRequest>? PurchaseOrderDeliveryScheduleRequests { get; set; }
    }

    public class PurchaseOrderDeliveryScheduleDto
    {
        public ulong Id { get; set; }
        public DateTime CreatedDate { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public string? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }
        public ulong PurchaseOrderDetailId { get; set; }
        public DateTime DeliveryDate { get; set; }
        public decimal Quantity { get; set; }
    }

    public class PurchaseOrderDeliveryScheduleRequest
    {
        public ulong Id { get; set; }
        public ulong PurchaseOrderDetailId { get; set; }
        public DateTime DeliveryDate { get; set; }
        public decimal Quantity { get; set; }
    }


    public class PurchaseRequestDto
    {
        public ulong Id { get; set; }

        public DateTime CreatedDate { get; set; }

        public string CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public string UpdatedBy { get; set; }

        public bool IsDeleted { get; set; }

        /// <summary>
        /// Purchase request number
        /// </summary>
        public string RequestNo { get; set; }

        /// <summary>
        /// Production plan calculation group
        /// </summary>
        public ulong? CalculationGroupId { get; set; }

        /// <summary>
        /// Factory requesting materials
        /// </summary>
        public ulong? FactoryId { get; set; }

        /// <summary>
        /// Purchase request date
        /// </summary>
        public DateTime RequestDate { get; set; }

        /// <summary>
        /// Required delivery date
        /// </summary>
        public DateTime? RequiredDate { get; set; }

        /// <summary>
        /// 1=Urgent, 2=Normal, 3=Low
        /// </summary>
        public int? Priority { get; set; }

        /// <summary>
        /// 1=Draft, 2=Submitted, 3=Approved, 4=Rejected, 5=PartiallyConverted, 6=Converted, 7=Cancelled, 8=Closed
        /// </summary>
        public int? Status { get; set; }

        /// <summary>
        /// Purchase request description
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Additional notes
        /// </summary>
        public string Note { get; set; }
    }

    public partial class PurchaseRequestDetailDto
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
        /// Purchase request header ID
        /// </summary>
        public ulong PurchaseRequestId { get; set; }

        /// <summary>
        /// Source production plan material ID
        /// </summary>
        public ulong? ProductionPlanMaterialId { get; set; }

        /// <summary>
        /// Material product ID
        /// </summary>
        public ulong ProductId { get; set; }

        /// <summary>
        /// Purchase unit ID
        /// </summary>
        public ulong UnitId { get; set; }

        /// <summary>
        /// Production material required quantity
        /// </summary>
        public decimal RequiredQty { get; set; }

        /// <summary>
        /// Quantity already reserved in inventory
        /// </summary>
        public decimal ReservedQty { get; set; }

        /// <summary>
        /// Purchase quantity requested
        /// </summary>
        public decimal RequestedQty { get; set; }

        /// <summary>
        /// Quantity converted to purchase orders
        /// </summary>
        public decimal OrderedQty { get; set; }

        /// <summary>
        /// Quantity received from suppliers
        /// </summary>
        public decimal ReceivedQty { get; set; }

        /// <summary>
        /// Cancelled purchase quantity
        /// </summary>
        public decimal CancelledQty { get; set; }

        /// <summary>
        /// Required delivery date for this material
        /// </summary>
        public DateTime? RequiredDate { get; set; }

        /// <summary>
        /// Detail notes
        /// </summary>
        public string Note { get; set; }
    }

    public class PurchaseRequestRequest
    {
        public string RequestNo { get; set; }
        public ulong? CalculationGroupId { get; set; }
        public ulong? FactoryId { get; set; }
        public DateTime RequestDate { get; set; }
        public DateTime? RequiredDate { get; set; }
        public int? Priority { get; set; }
        public int? Status { get; set; }
        public string? Description { get; set; }
        public string? Note { get; set; }
        public List<PurchaseRequestDetailRequest>? PurchaseRequestDetails { get; set; }
    }

    public partial class PurchaseRequestDetailRequest
    {
        public ulong Id { get; set; }
        public ulong PurchaseRequestId { get; set; }
        public ulong? ProductionPlanMaterialId { get; set; }
        public ulong ProductId { get; set; }
        public ulong UnitId { get; set; }
        public decimal RequiredQty { get; set; }
        public decimal ReservedQty { get; set; }
        public decimal RequestedQty { get; set; }
        public decimal OrderedQty { get; set; }
        public decimal ReceivedQty { get; set; }
        public decimal CancelledQty { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>
    /// Trạng thái Purchase Order
    /// </summary>
    public enum PurchaseOrderStatus
    {
        /// <summary>Nháp</summary>
        Draft = 1,

        /// <summary>Đã duyệt</summary>
        Approved = 2,

        /// <summary>Đã nhận một phần</summary>
        PartiallyReceived = 3,

        /// <summary>Đã nhận đủ</summary>
        FullyReceived = 4,

        /// <summary>Đã hủy</summary>
        Cancelled = 5,

        /// <summary>Đã đóng</summary>
        Closed = 6
    }
}
