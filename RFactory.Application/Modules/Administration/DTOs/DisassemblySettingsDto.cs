namespace RFactory.Application.Modules.Administration.DTOs;

public static class DisassemblySettingKeys
{
    public const string EnableManagement = "Disassembly.EnableManagement";
}

public class DisassemblySettingsDto
{
    public bool EnableManagement { get; set; }
}

public class UpdateDisassemblySettingsRequest
{
    public bool EnableManagement { get; set; }
}
