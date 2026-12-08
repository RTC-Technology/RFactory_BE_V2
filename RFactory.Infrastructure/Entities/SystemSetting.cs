#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// System-wide configuration key/value entry.
/// </summary>
public partial class SystemSetting
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public string SettingKey { get; set; } = string.Empty;
    public string SettingValue { get; set; }
    public string Description { get; set; }
}
