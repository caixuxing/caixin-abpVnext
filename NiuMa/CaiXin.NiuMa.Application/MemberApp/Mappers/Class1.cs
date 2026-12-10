using AutoMapper;
using CaiXin.NiuMa.Application.Contracts.MemberApp.Commands;
using CaiXin.NiuMa.Domain.Member;

namespace CaiXin.NiuMa.Application.MemberApp.Mappers;


public class NiuMaApplicationAutoMapperProfile : Profile
{
    public NiuMaApplicationAutoMapperProfile()
    {
        CreateMap<User, MemberRegistrationVo>()
            .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name.Value));
    }
}
