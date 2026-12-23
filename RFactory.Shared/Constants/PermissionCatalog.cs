namespace RFactory.Shared.Constants;

/// <summary>One permission: the code the API checks and the label an admin reads.</summary>
public sealed record PermissionSpec(string Code, string Name);

/// <summary>
/// A permission group, which is an entity. Its permissions are the actions on that entity —
/// the same shape the admin screen shows: pick the group on the left, see its actions on
/// the right.
/// </summary>
public sealed record PermissionGroupSpec(string Code, string Name, IReadOnlyList<PermissionSpec> Permissions);

/// <summary>
/// The full set of groups and permissions the application enforces, ready to be written
/// into the FunctionGroup / Function tables.
///
/// Codes come from <see cref="PermissionCodes"/> rather than being repeated as literals,
/// so the catalogue cannot drift away from what the endpoints actually check.
///
/// Names are Vietnamese because the Function table holds one language, same as Menu.
/// </summary>
public static class PermissionCatalog
{
    public static IReadOnlyList<PermissionGroupSpec> Groups { get; } = new PermissionGroupSpec[]
    {
        new("factory", "Nhà máy", new PermissionSpec[]
        {
            new(PermissionCodes.Factory.View,   "Xem danh sách nhà máy"),
            new(PermissionCodes.Factory.Add,    "Thêm nhà máy"),
            new(PermissionCodes.Factory.Edit,   "Sửa nhà máy"),
            new(PermissionCodes.Factory.Delete, "Xóa nhà máy"),
        }),
        new("area", "Khu vực", new PermissionSpec[]
        {
            new(PermissionCodes.Area.View,   "Xem danh sách khu vực"),
            new(PermissionCodes.Area.Add,    "Thêm khu vực"),
            new(PermissionCodes.Area.Edit,   "Sửa khu vực"),
            new(PermissionCodes.Area.Delete, "Xóa khu vực"),
        }),
        new("line", "Line", new PermissionSpec[]
        {
            new(PermissionCodes.Line.View,   "Xem danh sách line"),
            new(PermissionCodes.Line.Add,    "Thêm line"),
            new(PermissionCodes.Line.Edit,   "Sửa line"),
            new(PermissionCodes.Line.Delete, "Xóa line"),
        }),
        new("unit-category", "Nhóm đơn vị tính", new PermissionSpec[]
        {
            new(PermissionCodes.UnitCategory.View,   "Xem danh sách nhóm đơn vị"),
            new(PermissionCodes.UnitCategory.Add,    "Thêm nhóm đơn vị"),
            new(PermissionCodes.UnitCategory.Edit,   "Sửa nhóm đơn vị"),
            new(PermissionCodes.UnitCategory.Delete, "Xóa nhóm đơn vị"),
        }),
        new("unit-conversion", "Quy đổi đơn vị", new PermissionSpec[]
        {
            new(PermissionCodes.UnitConversion.View,   "Xem quy đổi đơn vị"),
            new(PermissionCodes.UnitConversion.Add,    "Thêm quy đổi"),
            new(PermissionCodes.UnitConversion.Edit,   "Sửa quy đổi"),
            new(PermissionCodes.UnitConversion.Delete, "Xóa quy đổi"),
        }),
        new("unit", "Đơn vị tính", new PermissionSpec[]
        {
            new(PermissionCodes.Unit.View,   "Xem danh sách đơn vị tính"),
            new(PermissionCodes.Unit.Add,    "Thêm đơn vị tính"),
            new(PermissionCodes.Unit.Edit,   "Sửa đơn vị tính"),
            new(PermissionCodes.Unit.Delete, "Xóa đơn vị tính"),
        }),
        new("product-type", "Loại sản phẩm", new PermissionSpec[]
        {
            new(PermissionCodes.ProductType.View,   "Xem danh sách loại sản phẩm"),
            new(PermissionCodes.ProductType.Add,    "Thêm loại sản phẩm"),
            new(PermissionCodes.ProductType.Edit,   "Sửa loại sản phẩm"),
            new(PermissionCodes.ProductType.Delete, "Xóa loại sản phẩm"),
        }),
        new("product", "Sản phẩm", new PermissionSpec[]
        {
            new(PermissionCodes.Product.View,   "Xem danh sách sản phẩm"),
            new(PermissionCodes.Product.Add,    "Thêm sản phẩm"),
            new(PermissionCodes.Product.Edit,   "Sửa sản phẩm"),
            new(PermissionCodes.Product.Delete, "Xóa sản phẩm"),
        }),
        new("bom", "Định mức nguyên vật liệu (BOM)", new PermissionSpec[]
        {
            new(PermissionCodes.Bom.View,   "Xem danh sách BOM"),
            new(PermissionCodes.Bom.Add,    "Thêm BOM"),
            new(PermissionCodes.Bom.Edit,   "Sửa BOM"),
            new(PermissionCodes.Bom.Delete, "Xóa BOM"),
        }),
        new("bom-detail", "Chi tiết BOM", new PermissionSpec[]
        {
            new(PermissionCodes.BomDetail.View,   "Xem chi tiết BOM"),
            new(PermissionCodes.BomDetail.Add,    "Thêm dòng BOM"),
            new(PermissionCodes.BomDetail.Edit,   "Sửa dòng BOM"),
            new(PermissionCodes.BomDetail.Delete, "Xóa dòng BOM"),
        }),
        new("shift", "Ca làm việc", new PermissionSpec[]
        {
            new(PermissionCodes.Shift.View,   "Xem danh sách ca làm việc"),
            new(PermissionCodes.Shift.Add,    "Thêm ca làm việc"),
            new(PermissionCodes.Shift.Edit,   "Sửa ca làm việc"),
            new(PermissionCodes.Shift.Delete, "Xóa ca làm việc"),
        }),
        new("shift-break", "Giờ nghỉ trong ca", new PermissionSpec[]
        {
            new(PermissionCodes.ShiftBreak.View,   "Xem giờ nghỉ trong ca"),
            new(PermissionCodes.ShiftBreak.Add,    "Thêm giờ nghỉ"),
            new(PermissionCodes.ShiftBreak.Edit,   "Sửa giờ nghỉ"),
            new(PermissionCodes.ShiftBreak.Delete, "Xóa giờ nghỉ"),
        }),
        new("machine-type", "Loại máy", new PermissionSpec[]
        {
            new(PermissionCodes.MachineType.View,   "Xem danh sách loại máy"),
            new(PermissionCodes.MachineType.Add,    "Thêm loại máy"),
            new(PermissionCodes.MachineType.Edit,   "Sửa loại máy"),
            new(PermissionCodes.MachineType.Delete, "Xóa loại máy"),
        }),
        new("machine", "Máy", new PermissionSpec[]
        {
            new(PermissionCodes.Machine.View,   "Xem danh sách máy"),
            new(PermissionCodes.Machine.Add,    "Thêm máy"),
            new(PermissionCodes.Machine.Edit,   "Sửa máy"),
            new(PermissionCodes.Machine.Delete, "Xóa máy"),
        }),
        new("organization", "Cơ cấu tổ chức", new PermissionSpec[]
        {
            new(PermissionCodes.Organization.View,   "Xem cơ cấu tổ chức"),
            new(PermissionCodes.Organization.Add,    "Thêm tổ chức"),
            new(PermissionCodes.Organization.Edit,   "Sửa tổ chức"),
            new(PermissionCodes.Organization.Delete, "Xóa tổ chức"),
        }),
        new("user", "Người dùng", new PermissionSpec[]
        {
            new(PermissionCodes.User.View,   "Xem danh sách người dùng"),
            new(PermissionCodes.User.Add,    "Thêm người dùng"),
            new(PermissionCodes.User.Edit,   "Sửa người dùng"),
            new(PermissionCodes.User.Delete, "Xóa người dùng"),
        }),
        new("user-group", "Nhóm người dùng", new PermissionSpec[]
        {
            new(PermissionCodes.UserGroup.View,   "Xem danh sách nhóm người dùng"),
            new(PermissionCodes.UserGroup.Add,    "Thêm nhóm người dùng"),
            new(PermissionCodes.UserGroup.Edit,   "Sửa nhóm, phân quyền và gán nhân viên"),
            new(PermissionCodes.UserGroup.Delete, "Xóa nhóm người dùng"),
        }),
        new("employee", "Nhân viên", new PermissionSpec[]
        {
            new(PermissionCodes.Employee.View,   "Xem danh sách nhân viên"),
            new(PermissionCodes.Employee.Add,    "Thêm nhân viên"),
            new(PermissionCodes.Employee.Edit,   "Sửa nhân viên"),
            new(PermissionCodes.Employee.Delete, "Xóa nhân viên"),
        }),
        new("function-group", "Nhóm quyền", new PermissionSpec[]
        {
            new(PermissionCodes.FunctionGroup.View,   "Xem danh sách nhóm quyền"),
            new(PermissionCodes.FunctionGroup.Add,    "Thêm nhóm quyền"),
            new(PermissionCodes.FunctionGroup.Edit,   "Sửa nhóm quyền"),
            new(PermissionCodes.FunctionGroup.Delete, "Xóa nhóm quyền"),
        }),
        new("function", "Quyền", new PermissionSpec[]
        {
            new(PermissionCodes.Function.View,   "Xem danh sách quyền"),
            new(PermissionCodes.Function.Add,    "Thêm quyền"),
            new(PermissionCodes.Function.Edit,   "Sửa quyền"),
            new(PermissionCodes.Function.Delete, "Xóa quyền"),
        }),
        new("menu", "Menu", new PermissionSpec[]
        {
            new(PermissionCodes.Menu.View,   "Xem khai báo menu"),
            new(PermissionCodes.Menu.Add,    "Thêm menu"),
            new(PermissionCodes.Menu.Edit,   "Sửa menu"),
            new(PermissionCodes.Menu.Delete, "Xóa menu"),
        }),
        new("warehouse", "Kho", new PermissionSpec[]
        {
            new(PermissionCodes.Warehouse.View,   "Xem danh sách kho"),
            new(PermissionCodes.Warehouse.Add,    "Thêm kho"),
            new(PermissionCodes.Warehouse.Edit,   "Sửa kho"),
            new(PermissionCodes.Warehouse.Delete, "Xóa kho"),
        }),
        new("warehouse-zone", "Khu vực trong kho", new PermissionSpec[]
        {
            new(PermissionCodes.WarehouseZone.View,   "Xem khu vực trong kho"),
            new(PermissionCodes.WarehouseZone.Add,    "Thêm khu vực trong kho"),
            new(PermissionCodes.WarehouseZone.Edit,   "Sửa khu vực trong kho"),
            new(PermissionCodes.WarehouseZone.Delete, "Xóa khu vực trong kho"),
        }),
        new("warehouse-location", "Vị trí lưu trữ", new PermissionSpec[]
        {
            new(PermissionCodes.WarehouseLocation.View,   "Xem vị trí lưu trữ"),
            new(PermissionCodes.WarehouseLocation.Add,    "Thêm vị trí lưu trữ"),
            new(PermissionCodes.WarehouseLocation.Edit,   "Sửa vị trí lưu trữ"),
            new(PermissionCodes.WarehouseLocation.Delete, "Xóa vị trí lưu trữ"),
        }),
        new("goods-receipt", "Phiếu nhập kho", new PermissionSpec[]
        {
            new(PermissionCodes.GoodsReceipt.View,   "Xem danh sách phiếu nhập"),
            new(PermissionCodes.GoodsReceipt.Add,    "Thêm phiếu nhập"),
            new(PermissionCodes.GoodsReceipt.Edit,   "Sửa phiếu nhập"),
            new(PermissionCodes.GoodsReceipt.Delete, "Xóa phiếu nhập"),
        }),
        new("goods-receipt-detail", "Chi tiết phiếu nhập", new PermissionSpec[]
        {
            new(PermissionCodes.GoodsReceiptDetail.View,   "Xem chi tiết phiếu nhập"),
            new(PermissionCodes.GoodsReceiptDetail.Add,    "Thêm dòng phiếu nhập"),
            new(PermissionCodes.GoodsReceiptDetail.Edit,   "Sửa dòng phiếu nhập"),
            new(PermissionCodes.GoodsReceiptDetail.Delete, "Xóa dòng phiếu nhập"),
        }),
        new("routing", "Quy trình sản xuất", new PermissionSpec[]
        {
            new(PermissionCodes.Routing.View,   "Xem danh sách quy trình"),
            new(PermissionCodes.Routing.Add,    "Thêm quy trình"),
            new(PermissionCodes.Routing.Edit,   "Sửa quy trình"),
            new(PermissionCodes.Routing.Delete, "Xóa quy trình"),
        }),
        new("routing-operation", "Công đoạn", new PermissionSpec[]
        {
            new(PermissionCodes.RoutingOperation.View,   "Xem danh sách công đoạn"),
            new(PermissionCodes.RoutingOperation.Add,    "Thêm công đoạn"),
            new(PermissionCodes.RoutingOperation.Edit,   "Sửa công đoạn"),
            new(PermissionCodes.RoutingOperation.Delete, "Xóa công đoạn"),
        }),
        new("settings", "Cài đặt", new PermissionSpec[]
        {
            new(PermissionCodes.Settings.View, "Xem cài đặt hệ thống"),
            new(PermissionCodes.Settings.Edit, "Sửa cài đặt hệ thống"),
        }),
        new("inspection-request", "Yêu cầu kiểm tra chất lượng", new PermissionSpec[]
        {
            new(PermissionCodes.InspectionRequest.View,   "Xem yêu cầu kiểm tra chất lượng"),
            new(PermissionCodes.InspectionRequest.Add,    "Thêm yêu cầu kiểm tra chất lượng"),
            new(PermissionCodes.InspectionRequest.Edit,   "Sửa yêu cầu kiểm tra chất lượng"),
            new(PermissionCodes.InspectionRequest.Delete, "Xóa yêu cầu kiểm tra chất lượng"),
        }),
        new("production-order", "Lệnh sản xuất", new PermissionSpec[]
        {
            new(PermissionCodes.ProductionOrder.View,           "Xem danh sách lệnh sản xuất"),
            new(PermissionCodes.ProductionOrder.Add,            "Thêm lệnh sản xuất"),
            new(PermissionCodes.ProductionOrder.Edit,           "Sửa lệnh sản xuất"),
            new(PermissionCodes.ProductionOrder.Delete,         "Xóa lệnh sản xuất"),
            new(PermissionCodes.ProductionOrder.Approve,        "Duyệt / phát hành lệnh sản xuất"),
            new(PermissionCodes.ProductionOrder.UpdateQcStatus, "Cập nhật trạng thái KTCL trước nhập kho"),
        }),
        new("packing-bom", "Định mức đóng gói", new PermissionSpec[]
        {
            new(PermissionCodes.PackingBom.View,   "Xem định mức đóng gói"),
            new(PermissionCodes.PackingBom.Add,    "Thêm định mức đóng gói"),
            new(PermissionCodes.PackingBom.Edit,   "Sửa định mức đóng gói"),
            new(PermissionCodes.PackingBom.Delete, "Xóa định mức đóng gói"),
        }),
        new("packing-order", "Lệnh đóng gói", new PermissionSpec[]
        {
            new(PermissionCodes.PackingOrder.View,    "Xem lệnh đóng gói"),
            new(PermissionCodes.PackingOrder.Add,     "Thêm lệnh đóng gói"),
            new(PermissionCodes.PackingOrder.Edit,    "Sửa lệnh đóng gói"),
            new(PermissionCodes.PackingOrder.Delete,  "Xóa lệnh đóng gói"),
            new(PermissionCodes.PackingOrder.Approve, "Duyệt lệnh đóng gói"),
        }),
        new("packing-execution", "Ghi nhận kết quả đóng gói", new PermissionSpec[]
        {
            new(PermissionCodes.PackingExecution.View,   "Xem tiến độ đóng gói"),
            new(PermissionCodes.PackingExecution.Add,    "Ghi nhận kết quả đóng gói"),
            new(PermissionCodes.PackingExecution.Edit,   "Sửa kết quả đóng gói"),
            new(PermissionCodes.PackingExecution.Delete, "Xóa kết quả đóng gói"),
        }),
        new("disassembly-bom", "Định mức tháo dỡ (BOM tháo dỡ)", new PermissionSpec[]
        {
            new(PermissionCodes.DisassemblyBom.View,   "Xem định mức tháo dỡ"),
            new(PermissionCodes.DisassemblyBom.Add,    "Thêm định mức tháo dỡ"),
            new(PermissionCodes.DisassemblyBom.Edit,   "Sửa định mức tháo dỡ"),
            new(PermissionCodes.DisassemblyBom.Delete, "Xóa định mức tháo dỡ"),
        }),
        new("disassembly-order", "Lệnh tháo dỡ", new PermissionSpec[]
        {
            new(PermissionCodes.DisassemblyOrder.View,    "Xem lệnh tháo dỡ"),
            new(PermissionCodes.DisassemblyOrder.Add,     "Thêm lệnh tháo dỡ"),
            new(PermissionCodes.DisassemblyOrder.Edit,    "Sửa lệnh tháo dỡ"),
            new(PermissionCodes.DisassemblyOrder.Delete,  "Xóa lệnh tháo dỡ"),
            new(PermissionCodes.DisassemblyOrder.Approve, "Duyệt lệnh tháo dỡ"),
        }),
        new("disassembly-statistic", "Phiếu thống kê tháo dỡ", new PermissionSpec[]
        {
            new(PermissionCodes.DisassemblyStatistic.View,   "Xem phiếu thống kê tháo dỡ"),
            new(PermissionCodes.DisassemblyStatistic.Add,    "Thêm phiếu thống kê tháo dỡ"),
            new(PermissionCodes.DisassemblyStatistic.Edit,   "Sửa phiếu thống kê tháo dỡ"),
            new(PermissionCodes.DisassemblyStatistic.Delete, "Xóa phiếu thống kê tháo dỡ"),
        }),
    };

    /// <summary>Every code in the catalogue, flattened.</summary>
    public static IReadOnlyList<string> AllCodes { get; } =
        Groups.SelectMany(g => g.Permissions).Select(p => p.Code).ToList();
}
