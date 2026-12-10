using AutoMapper;
using CaiXin.NiuMa.Application.Contracts.MemberApp.Commands;
using CaiXin.NiuMa.Domain.Member;

namespace CaiXin.NiuMa.Application.ObjectMapping.Members;


public class MemberMappingProfile : Profile
{
    public MemberMappingProfile()
    {
        CreateMap<User, MemberRegistrationVo>()
            .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name.Value));
    }
}
