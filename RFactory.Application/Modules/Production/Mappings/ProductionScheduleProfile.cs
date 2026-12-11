using AutoMapper;
using DocumentFormat.OpenXml.Spreadsheet;
using RFactory.Application.Modules.Production.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Production.Mappings
{
    public class ProductionScheduleProfile:Profile
    {
        public ProductionScheduleProfile()
        {
            CreateMap<Entities.ProductionSchedule, ProductionScheduleDto>();
            CreateMap<Entities.ProductionScheduleDetail, ProductionScheduleDetailDto>();
            CreateMap<Entities.ProductionScheduleChangeLog, ProductionScheduleChangeLogDto>();

            CreateMap<ProductionScheduleRequest, Entities.ProductionSchedule>();

            CreateMap<ProductionScheduleDetailRequest, Entities.ProductionScheduleDetail>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.ProductionScheduleId, opt => opt.Ignore());

            CreateMap<ProductionScheduleChangeLogRequest, Entities.ProductionScheduleChangeLog>();

            
        }
    }
}
