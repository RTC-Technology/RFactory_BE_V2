using AutoMapper;
using RFactory.Application.Modules.Production.DTOs;
using RFactory.Infrastructure.Entities;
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

            CreateMap<Entities.ProductionPlanMaterialReservation, ProductionPlanMaterialReservationDto>();
            CreateMap<Entities.ProductionPlanMaterialReservationDetail, ProductionPlanMaterialReservationDetailDto>();

            CreateMap<Entities.ProductionPlanMaterial, ProductionPlanMaterialDto>();
            CreateMap<Entities.ProductionPlanMaterialBalance, ProductionPlanMaterialBalanceDto>();
            CreateMap<Entities.ProductionPlanMaterialSource, ProductionPlanMaterialSourceDto>();


            CreateMap<ProductionPlanRequest, Entities.ProductionPlan>();

            CreateMap<ProductionPlanDto, Entities.ProductionPlan>();
            CreateMap<ProductionPlanDetailDto, Entities.ProductionPlanDetail>();
            CreateMap<ProductionPlanCalculationDto, Entities.ProductionPlanCalculation>();

            CreateMap<ProductionPlanMaterialDto, Entities.ProductionPlanMaterial>();
            CreateMap<ProductionPlanMaterialBalanceDto, Entities.ProductionPlanMaterialBalance>();
            CreateMap<ProductionPlanMaterialSourceDto, Entities.ProductionPlanMaterialSource>();

            CreateMap<ProductionPlanMaterialReservationDto, Entities.ProductionPlanMaterialReservation>();
            CreateMap<ProductionPlanMaterialReservationDetailDto, Entities.ProductionPlanMaterialReservationDetail>();

            CreateMap<ProductionPlanDetailRequest, Entities.ProductionPlanDetail>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.ProductionPlanId, opt => opt.Ignore());

            CreateMap<ProductionPlanDemandRequest, Entities.ProductionPlanDemand>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.ProductionPlanDetailId, opt => opt.Ignore());

            CreateMap<ProductionPlanCalculationRequest, Entities.ProductionPlanCalculation>();

            CreateMap<ProductionPlanMaterialRequest, Entities.ProductionPlanMaterial>();
            CreateMap<ProductionPlanMaterialBalanceRequest, Entities.ProductionPlanMaterialBalance>();
            CreateMap<ProductionPlanMaterialSourceRequest, Entities.ProductionPlanMaterialSource>();

            CreateMap<ProductionPlanMaterialReservationRequest, Entities.ProductionPlanMaterialReservation>();
            CreateMap<ProductionPlanMaterialReservationDetailRequest, Entities.ProductionPlanMaterialReservationDetail>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.ProductionPlanMaterialReservationId, opt => opt.Ignore());
        }
    }
}
