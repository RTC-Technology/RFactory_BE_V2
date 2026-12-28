using Microsoft.Extensions.DependencyInjection;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.Auth.Services;
using RFactory.Application.Modules.DeliveryNote.Services;
using RFactory.Application.Modules.Disassembly.Services;
using RFactory.Application.Modules.Equipment.Services;
using RFactory.Application.Modules.GoodsIssue.Services;
using RFactory.Application.Modules.GoodsReceipt.Services;
using RFactory.Application.Modules.HumanResources.Services;
using RFactory.Application.Modules.Inventory.Services;
using RFactory.Application.Modules.MasterData.Services;
using RFactory.Application.Modules.Organizations.Services;
using RFactory.Application.Modules.Packing.Services;
using RFactory.Application.Modules.PickingPlan.Services;
using RFactory.Application.Modules.Product.Services;
using RFactory.Application.Modules.Production.Services;
using RFactory.Application.Modules.PurchaseOrder.Services;
using RFactory.Application.Modules.QrCode.Services;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Application.Modules.Warehouses.Services;

namespace RFactory.Application.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // AutoMapper: scan this assembly for all Profile classes automatically
        services.AddAutoMapper(typeof(DependencyInjection).Assembly);

        // Backs the per-user permission cache below.
        services.AddMemoryCache();

        // Auth
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();

        // Administration
        // Registered before its consumers for readability only — DI resolves by type.
        // Singleton: the whole point is one flush signal shared by every request.
        services.AddSingleton<IPermissionCacheSignal, PermissionCacheSignal>();
        services.AddScoped<IUserPermissionService, UserPermissionService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IUserGroupService, UserGroupService>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<IFunctionGroupService, FunctionGroupService>();
        services.AddScoped<IFunctionService, FunctionService>();

        // MasterData
        services.AddScoped<IFactoryService, FactoryService>();
        services.AddScoped<IAreaService, AreaService>();
        services.AddScoped<ILineService, LineService>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IShiftService, ShiftService>();
        services.AddScoped<IShiftBreakService, ShiftBreakService>();
        services.AddScoped<IUnitCategoryService, UnitCategoryService>();
        services.AddScoped<IUnitService, UnitService>();
        services.AddScoped<IUnitConversionService, UnitConversionService>();
        services.AddScoped<ILabelTemplateService, LabelTemplateService>();
        services.AddScoped<IPackingSpecificationService, PackingSpecificationService>();
        services.AddScoped<IPackingNumberingRuleService, PackingNumberingRuleService>();

        // Product
        services.AddScoped<IProductTypeService, ProductTypeService>();
        services.AddScoped<IProductGroupService, ProductGroupService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IBomService, BomService>();
        services.AddScoped<IBomDetailService, BomDetailService>();
        services.AddScoped<IBomProductService, BomProductService>();
        services.AddScoped<IRoutingService, RoutingService>();
        services.AddScoped<IRoutingOperationService, RoutingOperationService>();
        services.AddScoped<IRoutingProductService, RoutingProductService>();

        // Production
        services.AddScoped<IProductionOrderService, ProductionOrderService>();
        services.AddScoped<IDetailedProductionPlanService, DetailedProductionPlanService>();

        // Equipment
        services.AddScoped<IMachineTypeService, MachineTypeService>();
        services.AddScoped<IMachineService, MachineService>();
        services.AddScoped<IMachineStatusService, MachineStatusService>();

        //Warehouse
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IWarehouseLocationService, WarehouseLocationService>();
        services.AddScoped<IWarehouseZoneService, WarehouseZoneService>();

        // Add other module services here as the project grows

        //GoodsReceipt
        services.AddScoped<IQcWarehouseGateService, QcWarehouseGateService>();
        services.AddScoped<IGoodsReceiptService, GoodsReceiptService>();
        services.AddScoped<IGoodsReceiptDetailService, GoodsReceiptDetailService>();

        //Warehouse
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IWarehouseLocationService, WarehouseLocationService>();

        //Supplier
        services.AddScoped<ISupplierService, SupplierService>();

        //HumanResources
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IPositionService, PositionService>();
        services.AddScoped<ISkillService, SkillService>();
        services.AddScoped<IEmployeeSkillService, EmployeeSkillService>();

        //GoodsIssue
        services.AddScoped<IGoodsIssueService, GoodsIssueService>();   
        services.AddScoped<IGoodsIssueDetailService, GoodsIssueDetailService>();

        //Inventory
        services.AddScoped<IInventoryService, InventoryService>();   
        services.AddScoped<IInventoryTransactionService, InventoryTransactionService>();   

        //Purchase Order
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();   
        services.AddScoped<IPurchaseOrderDetailService, PurchaseOrderDetailService>();
        services.AddScoped<IPurchaseOrderDeliveryScheduleService, PurchaseOrderDeliveryScheduleService>();

        services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
        services.AddScoped<IPurchaseRequestDetailService, PurchaseRequestDetailService>();

        //QrCode
        services.AddScoped<IQrCodeService, QrCodeService>();

        //Picking Plan
        services.AddScoped<IPickingPlanService, PickingPlanService>();
        services.AddScoped<IPickingPlanItemService, PickingPlanItemService>();
        services.AddScoped<IPickingPlanItemSourceService, PickingPlanItemSourceService>();
        services.AddScoped<IPickingPlanSourceService, PickingPlanSourceService>();
        services.AddScoped<IPickingTicketService, PickingTicketService>();
        services.AddScoped<IPickingTicketItemService, PickingTicketItemService>();

        //Delivery Note
        services.AddScoped<IDeliveryNoteService, DeliveryNoteService>();
        services.AddScoped<IDeliveryNoteItemService, DeliveryNoteItemService>();
        services.AddScoped<IDeliveryNoteSenderService, DeliveryNoteSenderService>();

        services.AddScoped<IDeliveryNoteSourceService, DeliveryNoteSourceService>();
        services.AddScoped<IDeliveryNoteReceiverService, DeliveryNoteReceiverService>();

        //Packing
        services.AddScoped<IPackingCheckService, PackingCheckService>();
        services.AddScoped<IPackingCheckItemService, PackingCheckItemService>();
        services.AddScoped<IPackingPackageService, PackingPackageService>();
        services.AddScoped<IPackingPackageItemService, PackingPackageItemService>();
        services.AddScoped<IPackingScanLogService, PackingScanLogService>();
        services.AddScoped<IPackingBomService, PackingBomService>();
        services.AddScoped<IPackingOrderService, PackingOrderService>();

        //Disassembly
        services.AddScoped<IDisassemblyBomService, DisassemblyBomService>();
        services.AddScoped<IDisassemblyOrderService, DisassemblyOrderService>();
        services.AddScoped<IDisassemblyStatisticService, DisassemblyStatisticService>();

        //Organization
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IWorkshopService, WorkshopService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IWorkCenterService, WorkCenterService>();

        services.AddScoped<IProductionTeamService, ProductionTeamService>();
        services.AddScoped<IProductionTeamEmployeeService, ProductionTeamEmployeeService>();

        //Quality
        services.AddScoped<ISystemSettingService, SystemSettingService>();
        services.AddScoped<IQualityInspectionRequestService, QualityInspectionRequestService>();
        services.AddScoped<IQualitySpecificationService, QualitySpecificationService>();
        services.AddScoped<IQualitySpecificationItemService, QualitySpecificationItemService>();
        services.AddScoped<IQualitySpecificationProductService, QualitySpecificationProductService>();

        services.AddScoped<IInspectionPlanService, InspectionPlanService>();
        services.AddScoped<IInspectionItemService, InspectionItemService>();
        services.AddScoped<IInspectionExecutionService, InspectionExecutionService>();
        services.AddScoped<IInspectionResultService, InspectionResultService>();

        services.AddScoped<IDefectService, DefectService>();
        services.AddScoped<IDefectGroupService, DefectGroupService>();

        services.AddScoped<ISamplingPlanService, SamplingPlanService>();
        services.AddScoped<ISamplingPlanRuleService, SamplingPlanRuleService>();

        //master data
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<ICustomerContactService, CustomerContactService>();

        services.AddScoped<ILotService, LotService>();
        services.AddScoped<ILotRuleService, LotRuleService>();
        services.AddScoped<ILotRuleSequenceService, LotRuleSequenceService>();
        services.AddScoped<IProductLotRuleService, ProductLotRuleService>();

        services.AddScoped<ISerialService, SerialService>();
        services.AddScoped<ISerialRuleService, SerialRuleService>();
        services.AddScoped<ISerialRuleSequenceService, SerialRuleSequenceService>();

        services.AddScoped<ITraceabilityRuleService, TraceabilityRuleService>();
        services.AddScoped<ITraceabilityRuleItemService, TraceabilityRuleItemService>();
        services.AddScoped<ITraceabilityTypeService, TraceabilityTypeService>();

        //Maintenance
        services.AddScoped<IMaintenanceTypeService, MaintenanceTypeService>();
        services.AddScoped<IMaintenanceChecklistService, MaintenanceChecklistService>();
        services.AddScoped<IMaintenanceChecklistItemService, MaintenanceChecklistItemService>();
        services.AddScoped<IMaintenancePlanService, MaintenancePlanService>();

        services.AddScoped<IMaintenanceOrderService, MaintenanceOrderService>();
        services.AddScoped<IMaintenanceOrderChecklistService, MaintenanceOrderChecklistService>();
        services.AddScoped<IMaintenanceOrderChecklistItemService, MaintenanceOrderChecklistItemService>();

        services.AddScoped<IFailureCodeService, FailureCodeService>();
        services.AddScoped<IFailureGroupService, FailureGroupService>();

        services.AddScoped<ICountryService, CountryService>();
        services.AddScoped<IProvinceService, ProvinceService>();
        services.AddScoped<IDistrictService, DistrictService>();
        services.AddScoped<IWardService, WardService>();

        services.AddScoped<ICurrencyService, CurrencyService>();

        //Production
        services.AddScoped<ISalesOrderService, SalesOrderService>();
        services.AddScoped<ISalesOrderItemService, SalesOrderItemService>();
        services.AddScoped<ISalesOrderPaymentScheduleService, SalesOrderPaymentScheduleService>();

        services.AddScoped<IProductionRequestService, ProductionRequestService>();
        services.AddScoped<IProductionRequestItemService, ProductionRequestItemService>();

        services.AddScoped<IProductionPlanService, ProductionPlanService>();
        services.AddScoped<IProductionPlanDetailService, ProductionPlanDetailService>();
        services.AddScoped<IProductionPlanDemandService, ProductionPlanDemandService>();

        services.AddScoped<IProductionPlanCalculationService, ProductionPlanCalculationService>();
        services.AddScoped<IProductionPlanFgBalanceService, ProductionPlanFgBalanceService>();


        services.AddScoped<IProductionPlanMaterialService, ProductionPlanMaterialService>();
        services.AddScoped<IProductionPlanMaterialBalanceService, ProductionPlanMaterialBalanceService>();
        services.AddScoped<IProductionPlanMaterialSourceService, ProductionPlanMaterialSourceService>();

        services.AddScoped<IProductionPlanBomService, ProductionPlanBomService>();

        services.AddScoped<IProductionPlanMaterialReservationService, ProductionPlanMaterialReservationService>();
        services.AddScoped<IProductionPlanMaterialReservationDetailService, ProductionPlanMaterialReservationDetailService>();

        services.AddScoped<IInventoryReservationService, InventoryReservationService>();


        //work calendar
        services.AddScoped<IWorkCalendarService, WorkCalendarService>();
        services.AddScoped<IWorkCalendarShiftService, WorkCalendarShiftService>();  
        services.AddScoped<IWorkCalendarExceptionService, WorkCalendarExceptionService>();  
        services.AddScoped<IWorkCalendarExceptionShiftService, WorkCalendarExceptionShiftService>();  
        services.AddScoped<IWorkCalendarAssignmentService, WorkCalendarAssignmentService>();

        //Production Schedule
        services.AddScoped<IProductionScheduleService, ProductionScheduleService>();  
        services.AddScoped<IProductionScheduleDetailService, ProductionScheduleDetailService>();

        //Production task
        services.AddScoped<IProductionTaskService, ProductionTaskService>();  
        services.AddScoped<IProductionTaskAssignmentService, ProductionTaskAssignmentService>();  
        services.AddScoped<IProductionTaskExecutionService, ProductionTaskExecutionService>();  
        services.AddScoped<IProductionTaskResultService, ProductionTaskResultService>();  


        services.AddScoped<IUnitConversionPartnerService, UnitConversionPartnerService>();  

        return services;
    }
}
