using CaiXin.NiuMa.Application.Contracts.MemberApp.Commands;
using Volo.Abp.FluentValidation;

namespace CaiXin.NiuMa.Application.Contracts;


[DependsOn(typeof(AbpFluentValidationModule))]

public class NiuMaApplicationContractsModule : AbpModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        // context.Services.AddFluentValidationClientsideAdapters();
        //context.Services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        //context.Services.AddValidatorsFromAssemblyContaining<MemberRegistrationDtoValidator>();
        //context.Services.AddValidatorsFromAssembly(typeof(AssemblyMarker).Assembly);
        return base.ConfigureServicesAsync(context);
    }
}