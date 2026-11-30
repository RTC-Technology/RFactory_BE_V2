using AutoMapper;
using RFactory.Application.Modules.Production.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Production.Mappings
{
    public class ProductionPlanProfile:Profile
    {
        public ProductionPlanProfile()
        {
            CreateMap<Entities.ProductionPlan, ProductionPlanDto>();
            CreateMap<Entities.ProductionPlanDetail, ProductionPlanDetailDto>();
            CreateMap<Entities.ProductionPlanDemand, ProductionPlanDemandDto>();
            CreateMap<Entities.ProductionPlanCalculation, ProductionPlanCalculationDto>();


            CreateMap<ProductionPlanRequest, Entities.ProductionPlan>();

            CreateMap<ProductionPlanDto, Entities.ProductionPlan>();
            CreateMap<ProductionPlanDetailDto, Entities.ProductionPlanDetail>();
            CreateMap<ProductionPlanCalculationDto, Entities.ProductionPlanCalculation>();

            CreateMap<ProductionPlanDetailRequest, Entities.ProductionPlanDetail>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.ProductionPlanId, opt => opt.Ignore());

            CreateMap<ProductionPlanDemandRequest, Entities.ProductionPlanDemand>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.ProductionPlanDetailId, opt => opt.Ignore());

            CreateMap<ProductionPlanCalculationRequest, Entities.ProductionPlanCalculation>();
        }
    }
}
