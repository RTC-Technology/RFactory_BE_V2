using AutoMapper;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.MasterData.Mappings;

/// <summary>
/// AutoMapper profile for the MasterData module. Register one profile per module and
/// let <c>AddApplication</c> scan the assembly so new modules wire up automatically.
/// </summary>
public class MasterDataProfile : Profile
{
    public MasterDataProfile()
    {
        CreateMap<Factory, FactoryDto>();
        CreateMap<CreateFactoryRequest, Factory>();
        CreateMap<UpdateFactoryRequest, Factory>();

        CreateMap<Area, AreaDto>();
        CreateMap<CreateAreaRequest, Area>();
        CreateMap<UpdateAreaRequest, Area>();

        CreateMap<Line, LineDto>();
        CreateMap<CreateLineRequest, Line>();
        CreateMap<UpdateLineRequest, Line>();

        CreateMap<Organization, OrganizationDto>();
        CreateMap<CreateOrganizationRequest, Organization>();
        CreateMap<UpdateOrganizationRequest, Organization>();
        CreateMap<UpdateOrganizationRequest, Organization>();

        // Shift.IsActive and Shift.CrossDay are nullable bit(1) columns (bool?/ulong?) but
        // travel as plain bools, the same treatment User.IsAdmin gets.
        CreateMap<Shift, ShiftDto>()
            .ForMember(dest => dest.IsActive, opt => opt.MapFrom(src => src.IsActive == true))
            .ForMember(dest => dest.CrossDay, opt => opt.MapFrom(src => src.CrossDay.HasValue && src.CrossDay.Value != 0));
        CreateMap<CreateShiftRequest, Shift>()
            .ForMember(dest => dest.CrossDay, opt => opt.MapFrom(src => src.CrossDay ? 1UL : 0UL));
        CreateMap<UpdateShiftRequest, Shift>()
            .ForMember(dest => dest.CrossDay, opt => opt.MapFrom(src => src.CrossDay ? 1UL : 0UL));

        CreateMap<UnitCategory, UnitCategoryDto>()
            .ForMember(dest => dest.IsActive, opt => opt.MapFrom(src => src.IsActive == true));
        CreateMap<CreateUnitCategoryRequest, UnitCategory>();
        CreateMap<UpdateUnitCategoryRequest, UnitCategory>();

        CreateMap<UnitConversion, UnitConversionDto>()
            .ForMember(dest => dest.IsActive, opt => opt.MapFrom(src => src.IsActive == true));
        CreateMap<UnitConversionRequest, UnitConversion>();
        CreateMap<UpdateUnitConversionRequest, UnitConversion>();

        CreateMap<Unit, UnitDto>()
            .ForMember(dest => dest.IsBaseUnit, opt => opt.MapFrom(src => src.IsBaseUnit.HasValue && src.IsBaseUnit.Value != 0))
            .ForMember(dest => dest.IsActive, opt => opt.MapFrom(src => src.IsActive == true));
        CreateMap<UnitRequest, Unit>()
            .ForMember(dest => dest.IsBaseUnit, opt => opt.MapFrom(src => src.IsBaseUnit ? 1UL : 0UL));
        CreateMap<UpdateUnitRequest, Unit>()
            .ForMember(dest => dest.IsBaseUnit, opt => opt.MapFrom(src => src.IsBaseUnit ? 1UL : 0UL));

        CreateMap<ShiftBreak, ShiftBreakDto>();
        CreateMap<CreateShiftBreakRequest, ShiftBreak>();
        CreateMap<UpdateShiftBreakRequest, ShiftBreak>();

        CreateMap<Supplier, SupplierDto>();
        CreateMap<CreateSupplierRequest, Supplier>();
        CreateMap<UpdateSupplierRequest, Supplier>();

        CreateMap<Customer, CustomerDto>();
        CreateMap<CustomerContact, CustomerContactDto>();
        CreateMap<CustomerRequest, Customer>();
        CreateMap<CustomerContactRequest, CustomerContact>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.CustomerId, opt => opt.Ignore());


        CreateMap<Lot, LotDto>();
        CreateMap<LotRule, LotRuleDto>();
        CreateMap<LotRuleSequence, LotRuleSequenceDto>();
        CreateMap<ProductLotRule, ProductLotRuleDto>();

        CreateMap<LotRequest, Lot>();
        CreateMap<LotRuleRequest, LotRule>();
        CreateMap<LotRuleSequenceRequest, LotRuleSequence>();
        CreateMap<ProductLotRuleRequest, ProductLotRule>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.LotRuleId, opt => opt.Ignore());


        CreateMap<Serial, SerialDto>();
        CreateMap<SerialRule, SerialRuleDto>();
        CreateMap<SerialRuleSequence, SerialRuleSequenceDto>();

        CreateMap<SerialRequest, Serial>();
        CreateMap<SerialRuleRequest, SerialRule>();
        CreateMap<SerialRuleSequenceRequest, SerialRuleSequence>();


        CreateMap<TraceabilityRule, TraceabilityRuleDto>();
        CreateMap<TraceabilityRuleItem, TraceabilityRuleItemDto>();
        CreateMap<TraceabilityType, TraceabilityTypeDto>();

        CreateMap<TraceabilityRuleRequest, TraceabilityRule>();
        CreateMap<TraceabilityRuleItemRequest, TraceabilityRuleItem>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.TraceabilityRuleId, opt => opt.Ignore());

        CreateMap<TraceabilityTypeRequest, TraceabilityType>();

        #region Maintenance
        CreateMap<MaintenanceType, MaintenanceTypeDto>();
        CreateMap<MaintenanceChecklist, MaintenanceChecklistDto>();
        CreateMap<MaintenanceChecklistItem, MaintenanceChecklistItemDto>();
        CreateMap<MaintenancePlan, MaintenancePlanDto>();

        CreateMap<MaintenanceOrder, MaintenanceOrderDto>();
        CreateMap<MaintenanceOrderChecklist, MaintenanceOrderChecklistDto>();
        CreateMap<MaintenanceOrderChecklistItem, MaintenanceOrderChecklistItemDto>();

        CreateMap<MaintenanceTypeRequest, MaintenanceType>();
        CreateMap<MaintenanceChecklistRequest, MaintenanceChecklist>();
        CreateMap<MaintenanceChecklistItemRequest, MaintenanceChecklistItem>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.MaintenanceChecklistId, opt => opt.Ignore());
        CreateMap<MaintenancePlanRequest, MaintenancePlan>();


        CreateMap<MaintenanceOrderRequest, MaintenanceOrder>();
        CreateMap<MaintenanceOrderChecklistRequest, MaintenanceOrderChecklist>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.MaintenanceOrderId, opt => opt.Ignore());

        CreateMap<MaintenanceOrderChecklistItemRequest, MaintenanceOrderChecklistItem>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.MaintenanceOrderChecklistId, opt => opt.Ignore());
        #endregion

        CreateMap<FailureCode, FailureCodeDto>();
        CreateMap<FailureGroup, FailureGroupDto>();

        CreateMap<FailureCodeRequest, FailureCode>();
        CreateMap<FailureGroupRequest, FailureGroup>();


        CreateMap<Country, CountryDto>();
        CreateMap<Province, ProvinceDto>();
        CreateMap<District, DistrictDto>();
        CreateMap<Ward, WardDto>();

        CreateMap<CountryRequest, Country>();
        CreateMap<ProvinceRequest, Province>();
        CreateMap<DistrictRequest, District>();
        CreateMap<WardRequest, Ward>();

        CreateMap<Currency, CurrencyDto>();
        CreateMap<CurrencyRequest, Currency>();


        #region WorkCalendar
        CreateMap<WorkCalendar, WorkCalendarDto>();
        CreateMap<WorkCalendarShift, WorkCalendarShiftDto>();
        CreateMap<WorkCalendarException, WorkCalendarExceptionDto>();
        CreateMap<WorkCalendarExceptionShift, WorkCalendarExceptionShiftDto>();
        CreateMap<WorkCalendarAssignment, WorkCalendarAssignmentDto>();

        CreateMap<WorkCalendarRequest, WorkCalendar>();

        CreateMap<WorkCalendarShiftRequest, WorkCalendarShift>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.WorkCalendarId, opt => opt.Ignore());

        CreateMap<WorkCalendarExceptionRequest, WorkCalendarException>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.WorkCalendarId, opt => opt.Ignore());

        CreateMap<WorkCalendarExceptionShiftRequest, WorkCalendarExceptionShift>();

        CreateMap<WorkCalendarAssignmentRequest, WorkCalendarAssignment>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.WorkCalendarId, opt => opt.Ignore());



        #endregion


        CreateMap<UnitConversionPartner, UnitConversionPartnerDto>();
        CreateMap<UnitConversionPartnerRequest, UnitConversionPartner>();

    }
}
