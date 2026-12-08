//using Serilog;

using Serilog;
using Serilog.Events;
using Serilog.Sinks.SystemConsole.Themes;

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

            var builder = WebApplication.CreateBuilder(args);

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Hangfire", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                // 添加固定的应用程序标识
                .Enrich.WithProperty("Application", "CaiXin.NiuMa")
                // 添加运行环境标识
                .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
                .WriteTo.Console(outputTemplate:"[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}",
                    theme: AnsiConsoleTheme.Code)
               
                .WriteTo.File("Logs/admin-.log",
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30,
                     outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"
                    )
                .CreateLogger();

            

            // 固定配置基路径到程序输出目录：从仓库根执行 dotnet run 时也能读到 appsettings.json
            builder.Configuration.SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true);
            builder.Host.UseAutofac();
            builder.Host.AddAppSettingsSecretsJson();
            builder.Host.UseSerilog();

            try
            {
                Log.Information("正在启API服务…");

                await builder.AddApplicationAsync<NiuMaHostModule>();

                var app = builder.Build();

                await app.InitializeApplicationAsync();

                await app.RunAsync();
            }
            catch (Exception ex) when (ex is not HostAbortedException)
            {
                Log.Fatal(ex, "API服务启动失败");
                throw;
            }
            finally
            {
                Log.CloseAndFlush();
            }


        }

    }


}
