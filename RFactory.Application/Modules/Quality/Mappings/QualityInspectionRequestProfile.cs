using AutoMapper;
using RFactory.Application.Modules.Quality.DTOs;
using RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Quality.Mappings;

public class QualityInspectionRequestProfile : Profile
{
    public QualityInspectionRequestProfile()
    {
        CreateMap<QualityInspectionRequest, QualityInspectionRequestDto>()
            .ForMember(dest => dest.References, opt => opt.Ignore())
            .ForMember(dest => dest.ExecutionCount, opt => opt.Ignore())
            .ForMember(dest => dest.ActiveExecutionCount, opt => opt.Ignore())
            .ForMember(dest => dest.CompletedExecutionCount, opt => opt.Ignore())
            .ForMember(dest => dest.SuggestedStatus, opt => opt.Ignore())
            .ForMember(dest => dest.SuggestedStatusReason, opt => opt.Ignore())
            .ForMember(dest => dest.Executions, opt => opt.Ignore());

        CreateMap<QualityInspectionRequestSaveRequest, QualityInspectionRequest>()
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.CreatedDate, opt => opt.Ignore())
            .ForMember(dest => dest.CreatedBy, opt => opt.Ignore())
            .ForMember(dest => dest.UpdatedDate, opt => opt.Ignore())
            .ForMember(dest => dest.UpdatedBy, opt => opt.Ignore())
            .ForMember(dest => dest.IsDeleted, opt => opt.Ignore())
            .ForMember(dest => dest.ReferencesJson, opt => opt.Ignore());

        CreateMap<InspectionExecution, LinkedInspectionExecutionSummaryDto>();
    }
}
