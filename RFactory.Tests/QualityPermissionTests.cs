using System.Linq;
using RFactory.Shared.Constants;
using Xunit;

namespace RFactory.Tests;

public class QualityPermissionTests
{
    [Fact]
    public void PermissionCatalog_ContainsInspectionRequestGroupWithAllCrudCodes()
    {
        var group = PermissionCatalog.Groups.FirstOrDefault(g => g.Code == "inspection-request");
        Assert.NotNull(group);

        var codes = group!.Permissions.Select(p => p.Code).ToHashSet();
        Assert.Contains(PermissionCodes.InspectionRequest.View, codes);
        Assert.Contains(PermissionCodes.InspectionRequest.Add, codes);
        Assert.Contains(PermissionCodes.InspectionRequest.Edit, codes);
        Assert.Contains(PermissionCodes.InspectionRequest.Delete, codes);
    }
}
