using System.Collections.Generic;

namespace RFactory.Application.Modules.Administration.DTOs;

public static class QcWarehouseSettingKeys
{
    public const string RequireBeforeWarehouseReceipt = "QC.RequireBeforeWarehouseReceipt";
    public const string ProductionStatusRule = "QC.ProductionStatusRule";
    public const string DeductInspectedQtyOnReceipt = "QC.DeductInspectedQtyOnReceipt";
    public const string AutoCreateReceipt = "QC.AutoCreateReceipt";
    public const string AutoCreateReceiptBy = "QC.AutoCreateReceiptBy";

    public static readonly string[] AllKeys =
    {
        RequireBeforeWarehouseReceipt,
        ProductionStatusRule,
        DeductInspectedQtyOnReceipt,
        AutoCreateReceipt,
        AutoCreateReceiptBy,
    };
}

public static class ProductionQcRules
{
    public const string AllApproved = "AllApproved";
    public const string AnyApproved = "AnyApproved";
    public const string LatestExecution = "LatestExecution";

    public static readonly IReadOnlySet<string> ValidRules = new HashSet<string>(System.StringComparer.Ordinal)
    {
        AllApproved,
        AnyApproved,
        LatestExecution,
    };
}

public class QcWarehouseSettingsDto
{
    public bool RequireBeforeWarehouseReceipt { get; set; }
    public string ProductionStatusRule { get; set; } = ProductionQcRules.AllApproved;
    public bool DeductInspectedQtyOnReceipt { get; set; }
    public bool AutoCreateReceipt { get; set; }
    public List<string> AutoCreateReceiptBy { get; set; } = new() { "Passed" };
}

public class UpdateQcWarehouseSettingsRequest
{
    public bool RequireBeforeWarehouseReceipt { get; set; }
    public string ProductionStatusRule { get; set; } = ProductionQcRules.AllApproved;
    public bool DeductInspectedQtyOnReceipt { get; set; }
    public bool AutoCreateReceipt { get; set; }
    public List<string>? AutoCreateReceiptBy { get; set; }
}
