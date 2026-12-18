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
    public class ProductionTaskProfile:Profile
    {
        public ProductionTaskProfile()
        {
            CreateMap<Entities.ProductionTask, ProductionTaskDto>();
            CreateMap<Entities.ProductionTaskAssignment, ProductionTaskAssignmentDto>();
            CreateMap<Entities.ProductionTaskExecution, ProductionTaskExecutionDto>();
            CreateMap<Entities.ProductionTaskResult, ProductionTaskResultDto>();

            CreateMap<ProductionTaskRequest, Entities.ProductionTask>();

            CreateMap<ProductionTaskAssignmentRequest, Entities.ProductionTaskAssignment>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.ProductionTaskId, opt => opt.Ignore());

            CreateMap<ProductionTaskExecutionRequest, Entities.ProductionTaskExecution>();
            //.ForMember(dest => dest.Id, opt => opt.Ignore())
            //.ForMember(dest => dest.ProductionTaskId, opt => opt.Ignore());

            CreateMap<ProductionTaskResultRequest, Entities.ProductionTaskResult>();
                //.ForMember(dest => dest.Id, opt => opt.Ignore())
                //.ForMember(dest => dest.ProductionTaskId, opt => opt.Ignore());


        }
    }
}
