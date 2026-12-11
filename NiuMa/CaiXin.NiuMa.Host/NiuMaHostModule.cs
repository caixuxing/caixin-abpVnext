using CaiXin.NiuMa.Application;
using CaiXin.NiuMa.Domain.Shared.Config;
using CaiXin.NiuMa.Host.Filter;
using CaiXin.NiuMa.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.OpenApi.Models;
using NUglify.Helpers;
using Swashbuckle.AspNetCore.SwaggerUI;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;
using Volo.Abp.Swashbuckle;

namespace CaiXin.NiuMa.Host
{

    [DependsOn(
             typeof(AbpAspNetCoreMvcModule),
             typeof(AbpAutofacModule),
             typeof(NiuMaInfrastructureModule),
             typeof(AbpSwashbuckleModule)
    )]
    public class NiuMaHostModule : AbpModule
    {

        public override void ConfigureServices(ServiceConfigurationContext context)
        {


            var configurationBuilder = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("Configs/PrivateColud.json", optional: false, reloadOnChange: true);
            context.Services.Configure<PrivateColud>(configurationBuilder.Build());




            context.Services.AddControllers(opt =>
            {
                //opt.ModelValidatorProviders.Clear();
                opt.Filters.Add(new ServiceFilterAttribute(typeof(ResultWrapperFilter)));
                opt.Filters.Add(new ServiceFilterAttribute(typeof(ResultExceptionFilter)));

                // 约定式控制器不会挂 ValidationInterceptor，这里在 MVC 层补 FluentValidation 校验
                opt.Filters.Add<FluentValidationActionFilter>();
                //opt.EnableEndpointRouting = false;
            })
             .AddViewLocalization(LanguageViewLocationExpanderFormat.Suffix)
             .AddApplicationPart(typeof(NiuMaApplicationModule).Assembly)
             .AddControllersAsServices();


            context.Services.AddAbpSwaggerGen(
                      options =>
                      {
                          options.SwaggerDoc("v1", new OpenApiInfo
                          {
                              Title = "NiuMa API",
                              Version = "v1"
                          });
                          Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "CaiXin.NiuMa.*.xml")
                          .Select(x => x)
                          .ForEach(item => options.IncludeXmlComments(item, true));

                          options.DocInclusionPredicate((docName, description) => true);
                      }
                  );
            base.ConfigureServices(context);
        }




        public override void PreConfigureServices(ServiceConfigurationContext context)
        {
            //
            PreConfigure<AbpAspNetCoreMvcOptions>(options =>
            {
                // 扫描 Application 层程序集，自动生成 API 控制器
                options.ConventionalControllers.Create(typeof(NiuMaApplicationModule).Assembly, opts =>
                {
                    //opts.RootPath = "caixin"; // 路由将变为 /api/my-api/book/...
                });
            });


            base.PreConfigureServices(context);
        }



        public override void OnApplicationInitialization(ApplicationInitializationContext context)
        {
            var app = context.GetApplicationBuilder();
            var env = context.GetEnvironment();
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseRouting();

            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "YueEbk API");
                options.RoutePrefix = "doc";
                options.DefaultModelsExpandDepth(-1);
                options.DocExpansion(DocExpansion.None);
            });

            app.UseConfiguredEndpoints();
            base.OnApplicationInitialization(context);
        }


    }
}
