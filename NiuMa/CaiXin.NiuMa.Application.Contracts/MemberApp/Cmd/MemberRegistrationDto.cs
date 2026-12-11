namespace CaiXin.NiuMa.Application.Contracts.MemberApp.Commands;




/// <summary>
/// 
/// </summary>
/// <param name="Id"></param>
/// <param name="Name"></param>
public record MemberRegistrationDto(string Id, string Name);


//[Dependency(ServiceLifetime.Transient)] 
public class MemberRegistrationDtoValidator : AbstractValidator<MemberRegistrationDto>
{
    public MemberRegistrationDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("用户名不能为空11")
            .Length(2, 20).WithMessage("用户名长度必须在2-20个字符之间");
    }
}




public class MemberRegistrationVo
{

    public string Id { get; set; }

    public string Name { get; set; }
}