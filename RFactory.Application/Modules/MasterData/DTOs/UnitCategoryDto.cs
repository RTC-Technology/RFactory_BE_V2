namespace RFactory.Application.Modules.MasterData.DTOs;

/// <summary>A family of comparable units — mass, length, time. Only units inside the
/// same category can sensibly convert into one another.</summary>
public class UnitCategoryDto
{
    public ulong Id { get; set; }
    public string UnitCategoryCode { get; set; } = string.Empty;
    public string UnitCategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

public class CreateUnitCategoryRequest
{
    public string UnitCategoryCode { get; set; } = string.Empty;
    public string UnitCategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateUnitCategoryRequest
{
    public string UnitCategoryCode { get; set; } = string.Empty;
    public string UnitCategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// A conversion between two units.
///
/// <see cref="FormulaType"/> is a plain int in the schema with no enum behind it, and the
/// table carries both a multiplier and a divisor — the pair is read as a ratio, so one
/// <c>FromUnit</c> equals <c>MultiplyValue / DivideValue</c> of <c>ToUnit</c>.
/// </summary>
public class UnitConversionDto
{
    public ulong Id { get; set; }
    public long? FromUnitId { get; set; }
    public long? ToUnitId { get; set; }
    public decimal? MultiplyValue { get; set; }
    public decimal? DivideValue { get; set; }
    public int FormulaType { get; set; }
    public bool IsActive { get; set; }
}

public class UnitConversionRequest
{
    public ulong Id { get; set; }
    public long? FromUnitId { get; set; }
    public long? ToUnitId { get; set; }
    public decimal? MultiplyValue { get; set; }
    public decimal? DivideValue { get; set; }
    public int FormulaType { get; set; }
    public bool IsActive { get; set; } = true;
}



public class UpdateUnitConversionRequest
{
    public long? FromUnitId { get; set; }
    public long? ToUnitId { get; set; }
    public decimal? MultiplyValue { get; set; }
    public decimal? DivideValue { get; set; }
    public int FormulaType { get; set; }
    public bool IsActive { get; set; }
}


public class UnitConversionPartnerDto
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
    /// 1: CUSTOMER, 2: SUPPLIER
    /// </summary>
    public int PartnerType { get; set; }

    /// <summary>
    /// Id của Customer hoặc Supplier
    /// </summary>
    public ulong PartnerId { get; set; }

    /// <summary>
    /// NULL = áp dụng chung cho mọi SP của đối tác
    /// </summary>
    public ulong? ProductId { get; set; }

    public ulong FromUnitId { get; set; }

    public ulong ToUnitId { get; set; }

    public decimal? MultiplyValue { get; set; }

    public decimal? DivideValue { get; set; }

    /// <summary>
    /// 1: MULTIPLY 2: DIVIDE
    /// </summary>
    public int FormulaType { get; set; }

    /// <summary>
    /// Ngày bắt đầu hiệu lực (NULL = vô thời hạn)
    /// </summary>
    public DateTime? EffectiveFrom { get; set; }

    /// <summary>
    /// Ngày hết hiệu lực
    /// </summary>
    public DateTime? EffectiveTo { get; set; }

    /// <summary>
    /// ĐVT mặc định khi lên đơn cho đối tác này
    /// </summary>
    public bool IsDefault { get; set; }

    public bool? IsActive { get; set; }

    public string Note { get; set; }
}
public class UnitConversionPartnerRequest
{
    public ulong Id { get; set; }
    public int PartnerType { get; set; }
    public ulong PartnerId { get; set; }
    public ulong? ProductId { get; set; }
    public ulong FromUnitId { get; set; }
    public ulong ToUnitId { get; set; }
    public decimal? MultiplyValue { get; set; }
    public decimal? DivideValue { get; set; }
    public int FormulaType { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsDefault { get; set; }
    public bool? IsActive { get; set; }
    public string? Note { get; set; }
}


public enum PARTNER_TYPE
{
    CUSTOMER = 1,
    SUPPLIER = 2
}