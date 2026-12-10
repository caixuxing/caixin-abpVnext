namespace CaiXin.NiuMa.Application.Contracts.MemberApp.Commands;

/// <summary>
///
/// </summary>
/// <param name="Id"></param>
/// <param name="Name"></param>
public record MemberRegistrationDto(string Id, string Name);


public class MemberRegistrationVo
{


    public string Id { get; set; }



    public string Name { get; set; }
}