using System.Collections.Generic;

namespace RFactory.Application.Modules.Administration.DTOs;

public static class PackingSettingKeys
{
    public const string EnableManagement = "Packing.EnableManagement";
    public const string EnableMinMaxConversion = "Packing.EnableMinMaxConversion";
    public const string PrePackQtyVariancePolicy = "Packing.PrePackQtyVariancePolicy";
    public const string BarcodeSeparator = "Packing.BarcodeSeparator";
    public const string BarcodeFields = "Packing.BarcodeFields";

    public static readonly string[] AllKeys =
    {
        EnableManagement,
        EnableMinMaxConversion,
        PrePackQtyVariancePolicy,
        BarcodeSeparator,
        BarcodeFields,
    };
}

public static class PackingQtyVariancePolicies
{
    public const string NoWarn = "NoWarn";
    public const string WarnAndAllow = "WarnAndAllow";
    public const string WarnAndBlock = "WarnAndBlock";

    public static readonly IReadOnlySet<string> ValidPolicies = new HashSet<string>(System.StringComparer.Ordinal)
    {
        NoWarn,
        WarnAndAllow,
        WarnAndBlock,
    };
}

public static class PackingBarcodeFieldKeys
{
    public const string PackageCode = "PackageCode";
    public const string PackingOrderNo = "PackingOrderNo";
    public const string ProductCode = "ProductCode";
    public const string ProductName = "ProductName";
    public const string LotNo = "LotNo";
    public const string ActualPrePackQty = "ActualPrePackQty";
    public const string ExpiryDate = "ExpiryDate";
    public const string ManufactureDate = "ManufactureDate";

    public static readonly string[] DefaultFields =
    {
        PackageCode,
        ProductCode,
        LotNo,
        ActualPrePackQty,
    };

    public static readonly IReadOnlySet<string> ValidFields = new HashSet<string>(System.StringComparer.Ordinal)
    {
        PackageCode,
        PackingOrderNo,
        ProductCode,
        ProductName,
        LotNo,
        ActualPrePackQty,
        ExpiryDate,
        ManufactureDate,
    };
}

public class PackingSettingsDto
{
    public bool EnableManagement { get; set; }
    public bool EnableMinMaxConversion { get; set; }
    public string PrePackQtyVariancePolicy { get; set; } = PackingQtyVariancePolicies.WarnAndAllow;
}

public class UpdatePackingSettingsRequest
{
    public bool EnableManagement { get; set; }
    public bool EnableMinMaxConversion { get; set; }
    public string PrePackQtyVariancePolicy { get; set; } = PackingQtyVariancePolicies.WarnAndAllow;
}

public class PackingBarcodeConfigDto
{
    public string Separator { get; set; } = "|";
    public List<string> Fields { get; set; } = new(PackingBarcodeFieldKeys.DefaultFields);
}

public class UpdatePackingBarcodeConfigRequest
{
    public string Separator { get; set; } = "|";
    public List<string> Fields { get; set; } = new(PackingBarcodeFieldKeys.DefaultFields);
}
