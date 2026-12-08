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
}
