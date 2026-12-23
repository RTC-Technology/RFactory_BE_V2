using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;

namespace RFactory.Application.Modules.Administration.Services;

public class SystemSettingService : ISystemSettingService
{
    private static readonly IReadOnlySet<string> ValidAutoCreateQualities =
        new HashSet<string>(StringComparer.Ordinal) { "Passed", "Repairable", "Downgraded" };

    private readonly RFactoryContext _context;

    public SystemSettingService(RFactoryContext context)
    {
        _context = context;
    }

    public Task<QcWarehouseSettingsDto> GetQcWarehouseSettingsAsync(CancellationToken ct = default)
        => ReadQcWarehouseSettingsAsync(_context, ct);

    public async Task<QcWarehouseSettingsDto> UpdateQcWarehouseSettingsAsync(
        UpdateQcWarehouseSettingsRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        var rule = string.IsNullOrWhiteSpace(request.ProductionStatusRule)
            ? ProductionQcRules.AllApproved
            : request.ProductionStatusRule.Trim();

        if (!ProductionQcRules.ValidRules.Contains(rule))
        {
            throw new BusinessException($"Quy tắc cập nhật trạng thái KTCL '{rule}' không hợp lệ.");
        }

        var autoCreateBy = (request.AutoCreateReceiptBy ?? new List<string>())
            .Where(v => !string.IsNullOrWhiteSpace(v) && ValidAutoCreateQualities.Contains(v.Trim()))
            .Select(v => v.Trim())
            .Distinct()
            .ToList();

        if (request.AutoCreateReceipt && autoCreateBy.Count == 0)
        {
            autoCreateBy.Add("Passed");
        }

        var existingRows = await _context.SystemSettings
            .Where(s => QcWarehouseSettingKeys.AllKeys.Contains(s.SettingKey))
            .ToListAsync(ct);

        var wasRequired = ParseBool(
            existingRows.FirstOrDefault(s => s.SettingKey == QcWarehouseSettingKeys.RequireBeforeWarehouseReceipt)?.SettingValue);

        var updates = new Dictionary<string, string>
        {
            [QcWarehouseSettingKeys.RequireBeforeWarehouseReceipt] = request.RequireBeforeWarehouseReceipt ? "true" : "false",
            [QcWarehouseSettingKeys.ProductionStatusRule] = rule,
            [QcWarehouseSettingKeys.DeductInspectedQtyOnReceipt] = request.DeductInspectedQtyOnReceipt ? "true" : "false",
            [QcWarehouseSettingKeys.AutoCreateReceipt] = request.AutoCreateReceipt ? "true" : "false",
            [QcWarehouseSettingKeys.AutoCreateReceiptBy] = JsonSerializer.Serialize(autoCreateBy),
        };

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        foreach (var (key, value) in updates)
        {
            var row = existingRows.FirstOrDefault(s => s.SettingKey == key);
            if (row is null)
            {
                _context.SystemSettings.Add(new SystemSetting
                {
                    CreatedDate = now,
                    CreatedBy = actor,
                    SettingKey = key,
                    SettingValue = value,
                });
            }
            else
            {
                row.SettingValue = value;
                row.UpdatedDate = now;
                row.UpdatedBy = actor;
            }
        }

        // When pre-warehouse QC is turned on (especially for the first time), initialize
        // existing ProductionOrders whose QcStatus is NULL to 0 ("Chưa kiểm tra").
        if (request.RequireBeforeWarehouseReceipt && (!wasRequired || await _context.ProductionOrders.AnyAsync(p => p.QcStatus == null, ct)))
        {
            var ordersToInit = await _context.ProductionOrders
                .Where(p => p.QcStatus == null)
                .ToListAsync(ct);

            foreach (var order in ordersToInit)
            {
                order.QcStatus = 0;
                order.UpdatedDate = now;
                order.UpdatedBy = actor;
            }
        }

        await _context.SaveChangesAsync(ct);

        return await GetQcWarehouseSettingsAsync(ct);
    }

    public static async Task<QcWarehouseSettingsDto> ReadQcWarehouseSettingsAsync(RFactoryContext context, CancellationToken ct = default)
    {
        var rows = await context.SystemSettings
            .AsNoTracking()
            .Where(s => QcWarehouseSettingKeys.AllKeys.Contains(s.SettingKey))
            .ToListAsync(ct);

        var map = rows.ToDictionary(s => s.SettingKey, s => s.SettingValue, StringComparer.OrdinalIgnoreCase);

        var rule = map.TryGetValue(QcWarehouseSettingKeys.ProductionStatusRule, out var ruleRaw) && !string.IsNullOrWhiteSpace(ruleRaw)
            ? ruleRaw.Trim()
            : ProductionQcRules.AllApproved;

        if (!ProductionQcRules.ValidRules.Contains(rule))
        {
            rule = ProductionQcRules.AllApproved;
        }

        return new QcWarehouseSettingsDto
        {
            RequireBeforeWarehouseReceipt = map.TryGetValue(QcWarehouseSettingKeys.RequireBeforeWarehouseReceipt, out var reqVal) && ParseBool(reqVal),
            ProductionStatusRule = rule,
            DeductInspectedQtyOnReceipt = map.TryGetValue(QcWarehouseSettingKeys.DeductInspectedQtyOnReceipt, out var dedVal) && ParseBool(dedVal),
            AutoCreateReceipt = map.TryGetValue(QcWarehouseSettingKeys.AutoCreateReceipt, out var autoVal) && ParseBool(autoVal),
            AutoCreateReceiptBy = ParseStringList(map.TryGetValue(QcWarehouseSettingKeys.AutoCreateReceiptBy, out var listVal) ? listVal : null),
        };
    }

    private static bool ParseBool(string? value)
        => !string.IsNullOrWhiteSpace(value) && bool.TryParse(value.Trim(), out var parsed) && parsed;

    private static List<string> ParseStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string> { "Passed" };
        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(json);
            return parsed is { Count: > 0 } ? parsed : new List<string> { "Passed" };
        }
        catch
        {
            return new List<string> { "Passed" };
        }
    }

    public Task<PackingSettingsDto> GetPackingSettingsAsync(CancellationToken ct = default)
        => ReadPackingSettingsAsync(_context, ct);

    public async Task<PackingSettingsDto> UpdatePackingSettingsAsync(
        UpdatePackingSettingsRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        var policy = string.IsNullOrWhiteSpace(request.PrePackQtyVariancePolicy)
            ? PackingQtyVariancePolicies.WarnAndAllow
            : request.PrePackQtyVariancePolicy.Trim();

        if (!PackingQtyVariancePolicies.ValidPolicies.Contains(policy))
        {
            throw new BusinessException($"Chính sách cảnh báo chênh lệch SL '{policy}' không hợp lệ.");
        }

        // If min/max is turned off, disable variance policy back to WarnAndAllow safely while keeping preference.
        var updates = new Dictionary<string, string>
        {
            [PackingSettingKeys.EnableManagement] = request.EnableManagement ? "true" : "false",
            [PackingSettingKeys.EnableMinMaxConversion] = request.EnableManagement && request.EnableMinMaxConversion ? "true" : "false",
            [PackingSettingKeys.PrePackQtyVariancePolicy] = policy,
        };

        await UpsertSettingKeysAsync(updates, currentUser, ct);
        return await GetPackingSettingsAsync(ct);
    }

    public Task<PackingBarcodeConfigDto> GetPackingBarcodeConfigAsync(CancellationToken ct = default)
        => ReadPackingBarcodeConfigAsync(_context, ct);

    public Task<DisassemblySettingsDto> GetDisassemblySettingsAsync(CancellationToken ct = default)
        => ReadDisassemblySettingsAsync(_context, ct);

    public async Task<DisassemblySettingsDto> UpdateDisassemblySettingsAsync(
        UpdateDisassemblySettingsRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        var updates = new Dictionary<string, string>
        {
            [DisassemblySettingKeys.EnableManagement] = request.EnableManagement ? "true" : "false",
        };
        await UpsertSettingKeysAsync(updates, currentUser, ct);
        return await GetDisassemblySettingsAsync(ct);
    }

    public static async Task<DisassemblySettingsDto> ReadDisassemblySettingsAsync(RFactoryContext context, CancellationToken ct = default)
    {
        var row = await context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SettingKey == DisassemblySettingKeys.EnableManagement, ct);

        return new DisassemblySettingsDto
        {
            EnableManagement = row is not null && ParseBool(row.SettingValue),
        };
    }

    public async Task<PackingBarcodeConfigDto> UpdatePackingBarcodeConfigAsync(
        UpdatePackingBarcodeConfigRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        var separator = string.IsNullOrEmpty(request.Separator) ? "|" : request.Separator.Trim();
        if (separator.Length > 5)
        {
            throw new BusinessException("Ký tự ngăn cách tối đa 5 ký tự.");
        }

        var fields = (request.Fields ?? new List<string>())
            .Where(f => !string.IsNullOrWhiteSpace(f) && PackingBarcodeFieldKeys.ValidFields.Contains(f.Trim()))
            .Select(f => f.Trim())
            .Distinct()
            .ToList();

        if (fields.Count == 0)
        {
            throw new BusinessException("Phải chọn ít nhất một trường dữ liệu cho mã vạch / mã QR.");
        }

        var updates = new Dictionary<string, string>
        {
            [PackingSettingKeys.BarcodeSeparator] = separator,
            [PackingSettingKeys.BarcodeFields] = JsonSerializer.Serialize(fields),
        };

        await UpsertSettingKeysAsync(updates, currentUser, ct);
        return await GetPackingBarcodeConfigAsync(ct);
    }

    public static async Task<PackingSettingsDto> ReadPackingSettingsAsync(RFactoryContext context, CancellationToken ct = default)
    {
        var keys = new[]
        {
            PackingSettingKeys.EnableManagement,
            PackingSettingKeys.EnableMinMaxConversion,
            PackingSettingKeys.PrePackQtyVariancePolicy,
        };
        var rows = await context.SystemSettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.SettingKey))
            .ToListAsync(ct);

        var map = rows.ToDictionary(s => s.SettingKey, s => s.SettingValue, StringComparer.OrdinalIgnoreCase);

        var policy = map.TryGetValue(PackingSettingKeys.PrePackQtyVariancePolicy, out var polRaw) && !string.IsNullOrWhiteSpace(polRaw)
            ? polRaw.Trim()
            : PackingQtyVariancePolicies.WarnAndAllow;

        if (!PackingQtyVariancePolicies.ValidPolicies.Contains(policy))
        {
            policy = PackingQtyVariancePolicies.WarnAndAllow;
        }

        var enableManagement = map.TryGetValue(PackingSettingKeys.EnableManagement, out var enVal) && ParseBool(enVal);
        return new PackingSettingsDto
        {
            EnableManagement = enableManagement,
            EnableMinMaxConversion = enableManagement && map.TryGetValue(PackingSettingKeys.EnableMinMaxConversion, out var mmVal) && ParseBool(mmVal),
            PrePackQtyVariancePolicy = policy,
        };
    }

    public static async Task<PackingBarcodeConfigDto> ReadPackingBarcodeConfigAsync(RFactoryContext context, CancellationToken ct = default)
    {
        var keys = new[] { PackingSettingKeys.BarcodeSeparator, PackingSettingKeys.BarcodeFields };
        var rows = await context.SystemSettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.SettingKey))
            .ToListAsync(ct);

        var map = rows.ToDictionary(s => s.SettingKey, s => s.SettingValue, StringComparer.OrdinalIgnoreCase);
        var sep = map.TryGetValue(PackingSettingKeys.BarcodeSeparator, out var sepRaw) && !string.IsNullOrWhiteSpace(sepRaw)
            ? sepRaw
            : "|";

        List<string> fields;
        if (map.TryGetValue(PackingSettingKeys.BarcodeFields, out var fieldsRaw) && !string.IsNullOrWhiteSpace(fieldsRaw))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<string>>(fieldsRaw);
                fields = parsed is { Count: > 0 } ? parsed : new List<string>(PackingBarcodeFieldKeys.DefaultFields);
            }
            catch
            {
                fields = new List<string>(PackingBarcodeFieldKeys.DefaultFields);
            }
        }
        else
        {
            fields = new List<string>(PackingBarcodeFieldKeys.DefaultFields);
        }

        return new PackingBarcodeConfigDto
        {
            Separator = sep,
            Fields = fields,
        };
    }

    private async Task UpsertSettingKeysAsync(Dictionary<string, string> updates, string currentUser, CancellationToken ct)
    {
        var keys = updates.Keys.ToList();
        var existingRows = await _context.SystemSettings
            .Where(s => keys.Contains(s.SettingKey))
            .ToListAsync(ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        foreach (var (key, value) in updates)
        {
            var row = existingRows.FirstOrDefault(s => s.SettingKey == key);
            if (row is null)
            {
                _context.SystemSettings.Add(new SystemSetting
                {
                    CreatedDate = now,
                    CreatedBy = actor,
                    SettingKey = key,
                    SettingValue = value,
                });
            }
            else
            {
                row.SettingValue = value;
                row.UpdatedDate = now;
                row.UpdatedBy = actor;
            }
        }

        await _context.SaveChangesAsync(ct);
    }
}
