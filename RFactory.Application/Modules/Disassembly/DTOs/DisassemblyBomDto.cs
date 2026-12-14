using System;
using System.Collections.Generic;

namespace RFactory.Application.Modules.Disassembly.DTOs;

public class DisassemblyBomFilterDto
{
    public string? Keyword { get; set; }
    public ulong? SourceProductId { get; set; }
    public bool? IsActive { get; set; }
}

public class DisassemblyBomDto
{
    public ulong Id { get; set; }
    public string BomCode { get; set; } = string.Empty;
    public string BomName { get; set; } = string.Empty;

    public ulong SourceProductId { get; set; }
    public string? SourceProductCode { get; set; }
    public string? SourceProductName { get; set; }

    public ulong SourceUnitId { get; set; }
    public string? SourceUnitName { get; set; }

    /// <summary>1=FixedPercentage (% thu hồi), 2=FixedQuantity (SL cố định)</summary>
    public int BomType { get; set; }
    public decimal LossRatePercent { get; set; }
    public decimal AfterLossFactor => Math.Max(0m, 1m - (LossRatePercent / 100m));

    public string? Version { get; set; }
    public DateTime? EffectiveDate { get; set; }
    public ulong? RoutingId { get; set; }
    public int EstimatedDurationMinutes { get; set; }

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public string? Remark { get; set; }
    public DateTime CreatedDate { get; set; }

    public List<DisassemblyBomOutputDto> Outputs { get; set; } = new();
    public List<DisassemblyBomOperationDto> Operations { get; set; } = new();
}

public class DisassemblyBomOutputDto
{
    public ulong Id { get; set; }
    public ulong DisassemblyBomId { get; set; }
    public ulong RecoveredProductId { get; set; }
    public string? RecoveredProductCode { get; set; }
    public string? RecoveredProductName { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }
    public int OutputNature { get; set; }
    public decimal RecoveryRatePercent { get; set; }
    public decimal FixedQuantity { get; set; }
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

public class DisassemblyBomOperationDto
{
    public ulong Id { get; set; }
    public int SequenceNo { get; set; }
    public string OperationCode { get; set; } = string.Empty;
    public string OperationName { get; set; } = string.Empty;
    public int EstimatedMinutes { get; set; }
    public string? Description { get; set; }
}

public class SaveDisassemblyBomRequest
{
    public string? BomCode { get; set; }
    public string BomName { get; set; } = string.Empty;
    public ulong SourceProductId { get; set; }
    public ulong SourceUnitId { get; set; }
    public int BomType { get; set; } = 1;
    public decimal LossRatePercent { get; set; }
    public string? Version { get; set; }
    public DateTime? EffectiveDate { get; set; }
    public ulong? RoutingId { get; set; }
    public int EstimatedDurationMinutes { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remark { get; set; }

    public List<SaveDisassemblyBomOutputRequest> Outputs { get; set; } = new();
    public List<SaveDisassemblyBomOperationRequest> Operations { get; set; } = new();
}

public class SaveDisassemblyBomOutputRequest
{
    public ulong RecoveredProductId { get; set; }
    public ulong? UnitId { get; set; }
    public int OutputNature { get; set; } = 1;
    public decimal RecoveryRatePercent { get; set; }
    public decimal FixedQuantity { get; set; }
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

public class SaveDisassemblyBomOperationRequest
{
    public int SequenceNo { get; set; } = 1;
    public string OperationCode { get; set; } = string.Empty;
    public string OperationName { get; set; } = string.Empty;
    public int EstimatedMinutes { get; set; }
    public string? Description { get; set; }
}

public class ToggleDisassemblyBomActiveRequest
{
    public bool IsActive { get; set; }
}
