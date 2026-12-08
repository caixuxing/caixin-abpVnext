//using Serilog;

using Serilog;
using Serilog.Events;

namespace CaiXin.NiuMa.Host
{
    public static class Program
    {


        /// <summary>
        /// 应用程序主入口点
        /// 配置依赖注入、中间件管道并启动Web服务器
        /// </summary>
        /// <param name="args">命令行参数</param>
        /// <returns>异步任务</returns>
        public static async Task Main(string[] args)
        {



            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Hangfire", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File("Logs/admin-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30)
                .CreateLogger();

            var builder = WebApplication.CreateBuilder(args);

            // 固定配置基路径到程序输出目录：从仓库根执行 dotnet run 时也能读到 appsettings.json
            builder.Configuration.SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true);

            builder.Host.UseAutofac();
            builder.Host.AddAppSettingsSecretsJson();
            builder.Host.UseSerilog();



            try
            {
                //builder.Host.AddAppSettingsSecretsJson().UseAutofac();
                await builder.AddApplicationAsync<NiuMaHostModule>();
                var app = builder.Build();
                await app.InitializeApplicationAsync();
                await app.RunAsync();
            }
            catch (Exception ex)
            {
                //Log.Fatal(ex, "应用程序启动失败");
                Console.WriteLine($"启动失败：{ex.Message}");
                Console.WriteLine("应用程序异常退出...");
            }
            finally
            {
                //await Log.CloseAndFlushAsync();
            }
        }

    }


}
