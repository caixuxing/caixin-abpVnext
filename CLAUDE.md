# CLAUDE.md

本文件为 Claude Code（claude.ai/code）在本仓库中工作时提供指导。

## 概览

基于 **ABP Framework 8.2.3** 的 .NET 8 模块化单体应用（DDD 分层、Autofac、约定式依赖注入）。解决方案为 `CaiXin.sln`，分为两套工程：

- `Framework/CaiXin.*` —— 共享平台层：DDD 基础工程、集中式 EF Core 持久化、事件总线封装、Hangfire 后台任务、统一响应/结果模型。
- `NiuMa/CaiXin.NiuMa.*` —— 业务模块（"NiuMa"），按 ABP DDD 分层。
- `NiuMa/BlazorApp1` —— 独立的 Blazor 模板项目，仅作草稿/演示用，**未**接入 ABP。
- 可运行宿主：`NiuMa/CaiXin.NiuMa.Host`（API）、`NiuMa/CaiXin.NiuMa.WebUI`（MVC/Razor）、`NiuMa/CaiXin.NiuMa.WebBlazor`（BootstrapBlazor）。

技术栈：EF Core 8 + SQL Server、FluentValidation、Mapster、Dapper、CAP（RabbitMQ）分布式事件、Hangfire（Redis）后台任务、Serilog、Swashbuckle。

## 常用命令

```bash
# 编译整个解决方案
dotnet build CaiXin.sln

# 运行各宿主（每个宿主从自己的项目目录读取配置 —— 见「注意事项」）
dotnet run --project NiuMa/CaiXin.NiuMa.Host          # API + Swagger  http://localhost:5063/doc
dotnet run --project NiuMa/CaiXin.NiuMa.WebUI         # MVC + Swagger  http://localhost:5217/swagger
dotnet run --project NiuMa/CaiXin.NiuMa.WebBlazor     # Blazor         http://localhost:5193
dotnet watch run --project NiuMa/CaiXin.NiuMa.WebUI

# 应用数据库迁移并初始化种子数据
dotnet run --project NiuMa/CaiXin.NiuMa.DbMigrator
```

`NiuMa/CaiXin.NiuMa.DbMigrator` 会执行 `NiuMaDbMigrationService.MigrateAsync()`（先运行各 schema 迁移器，再执行所有 `IDataSeedContributor`）。另外，宿主启动时也会通过 `CaiXinEntityFrameworkCoreModule.OnApplicationInitialization` 自动调用 `Database.Migrate()`。

**测试：** 解决方案中没有测试工程，`dotnet test` 不会发现任何测试。若需新增测试工程，应遵循 ABP 测试约定（`Volo.Abp.TestBase` + xUnit）。

**新增迁移：** 设计时工厂 `CaiXinDbContextFactory` 从**当前工作目录**读取 `appsettings.json`，而迁移文件位于 `Framework/CaiXin.EntityFrameworkCore/Migrations`。请在一个包含 `Default` 连接字符串的 `appsettings.json` 目录下执行 EF 命令，例如：

```bash
cd NiuMa/CaiXin.NiuMa.DbMigrator
dotnet ef migrations add <Name> --project ../../Framework/CaiXin.EntityFrameworkCore
```

`Project.md` 记录了 Visual Studio 程序包管理器控制台（PMC）的等价命令（`Add-Migration Init` / `Update-Database`）。该文件是 GBK 编码——`Write`/`Edit` 会拒绝写入；如需修改，请使用能保持编码的 shell 命令。

## 架构

### 工程 / 模块依赖图

```
NiuMa.Domain                -> Framework/CaiXin.Domain
NiuMa.Domain.Shared         -> Framework/CaiXin.Domain.Shared   (ApiResult, WrapResult, WrapResultAttribute)
NiuMa.Application.Contracts -> Framework/CaiXin.Application.Contracts (IEventBase/EventBaseDto) + Domain.Shared
NiuMa.Application           -> Framework/CaiXin.Application, Framework/CaiXin.EventBus, Application.Contracts, Infrastructure
NiuMa.Infrastructure        -> Framework/CaiXin.EntityFrameworkCore + Framework/CaiXin.BackgroundJob
Framework/CaiXin.EntityFrameworkCore -> NiuMa.Domain          （框架层依赖业务层 —— 见「注意事项」）
```

ABP 模块依赖关系：`NiuMaApplicationModule` 依赖 `NiuMaInfrastructureModule`（→ `CaiXinEntityFrameworkCoreModule`、`CaiXinBackgroundJobModule`）、`NiuMaApplicationContractsModule`、`NiuMaDomainModule` 和 `CaiXinEventBusModule`。三个 Web 宿主都只依赖 `NiuMaApplicationModule`，因此整个技术栈会被传递加载。

### 持久化

- 整个解决方案只有**一个全局 `CaiXinContext`**，位于 `Framework/CaiXin.EntityFrameworkCore`，标注 `[ConnectionStringName("Default")]`。DbSet 在 `CaiXinContextDbSet.cs` 中声明（`User`、`SysUser`、`EmployeeAgg`）。
- 实体映射位于 `Framework/CaiXin.EntityFrameworkCore/EntityConfigs/*`，由 `ApplyConfigurationsFromAssembly(typeof(CaiXinContext).Assembly)` 发现。`NiuMa/CaiXin.NiuMa.Infrastructure/EntityConfigs/UserConfig.cs` 是重复文件，位于另一个程序集，**不会**被应用。
- SQL 序列 `EmployeeNumberSeq`（从 10001 开始）在 `CaiXinContext.OnModelCreating` 中声明，并在 `EmployeeService.GenerateNextEmployeeNumberAsync` 中通过原生 SQL 取号。
- 仓储实现在 `NiuMa.Infrastructure/Repository`：EF Core 仓储（`EmployeeRepository`、`UserRepository`，继承自 `EfCoreRepository<CaiXinContext, T, Guid>`），以及一个 Dapper 读模型查询（`MemberPageQuery`，实现 `IPageQuery<,>`）。ABP 默认仓储也已注册（`AddDefaultRepositories(includeAllEntities: true)`）。
- SQL Server 使用 ABP 顺序 GUID（`SequentialAtEnd`）。

### 领域模式

- 聚合根继承 `AggregateRoot<Guid>`：私有 setter、私有无参构造函数、静态工厂方法（`EmployeeAgg.Create`）以及行为方法（`Resign`）。实现 `IFullAuditedObject` 与 `IMultiTenant`（审计字段 `Creator`、`LastModifier`、`Deleter` 为手写）。
- 值对象使用 C# record（`Domain/Member/ValueObjects` 中的 `UserName`、`UserPassword`），在静态 `Create` 工厂中校验。
- FluentValidation 校验器（如 `CreateEmployeeValidator`）在实体工厂内部通过 `EntityValidationHelper.Validate(...)` 调用，校验失败抛出 `AbpValidationException`；它们**不**从 DI 容器解析。
- 领域事件通过 `AddLocalEvent(...)` 发布（如 `CreateEmployeeEto`）。
- 规约（`ISpecification<T>`）、端口（`IPageQuery<,>`）和仓储接口都定义在 Domain 工程中。

### 应用层

- 应用服务继承 `ApplicationService`；请求/DTO/查询类型按 `Application.Contracts/<Feature>/{Cmd,Dto,Qry}` 分组。`EmployeeService` 是 `internal`，通过 `[ExposeServices(typeof(IEmployeeService))]` 暴露。
- 授权使用 ABP 权限：类级 `[Authorize(CorePermissions.Employees.Default)]`，并通过 `[AllowAnonymous]` / 方法级 `[Authorize(...)]` 覆盖，以及方法内 `IAuthorizationService.AuthorizeAsync` 校验。
- 对象映射使用 **Mapster**（`.Adapt<TDto>()`），不是 AutoMapper。
- 工作单元（UoW）默认自动生效；`MemberService` 显式标注 `[UnitOfWork]` 并调用 `CurrentUnitOfWork.SaveChangesAsync()`。
- 抛出 `BusinessException` / `UserFriendlyException` / `AbpValidationException`，由 MVC 过滤器转换为统一包装响应。

### 事件

- **本地事件：** ABP `ILocalEventBus.PublishAsync(...)` 配合以 transient 注册的 `ILocalEventHandler<T>` 实现。示例：`MemberService.CreateAsync` 发布 `MemberRegistrationEto`，在 `MemberApp/EventHadler/`（拼写错误的目录）和 `MemberApp/EventHandler/` 中各有一个处理器——两者都会执行。
- **分布式事件（CAP）：** `CaiXinEventBusModule` 调用 `AddCap(...)`，配置 RabbitMQ 传输、SQL Server 存储以及位于 `/cap` 的仪表盘。`CaiXinEntityFrameworkCoreModule` 也调用了 `AddCap(x => x.UseEntityFramework<CaiXinContext>() ...)`。订阅通过 `ICapSubscribe` 类上的 `[CapSubscribe("topic")]` 实现（见 `MemberApp/Subscribe/Class1.cs`）。`Framework/CaiXin.EventBus/Implements` 提供 `ICaiXinDistributedEventBus` / `ICaiXinLocalEventBus` 封装，要求事件实现 `IEventBase` 且 `EventName` 非空。
- `CaiXinEventBusModule` 中的配置为硬编码（RabbitMQ 主机/凭据、SQL 连接）。切换环境时需注意。

### 后台任务

- Hangfire 在 `Framework/CaiXin.BackgroundJob/CaiXinBackgroundJobModule.cs` 中配置，使用 Redis 存储（`Redis:ConnectionString`、`Redis:DatabaseId`），仪表盘位于 `/hangfire`，服务器名为 `CaiXinService`。
- 应用级任务抽象为 `CaiXin.BackgroundJob/IJob<TArgs>.ExecuteAsync(TArgs)`。实现位于 `NiuMa.Infrastructure/BackgroundJob/Handler/*`；通过 `IBackgroundJobClient.Enqueue(() => job.ExecuteAsync(args))` 入队（见 `NotificationServiceEventHandler`）。

### Web 宿主

- 每个宿主都遵循 ABP 启动模式：`builder.AddApplicationAsync<TModule>()` → `app.InitializeApplicationAsync()`，中间件在模块的 `OnApplicationInitialization` 中注册。
- `CaiXin.NiuMa.Host` 从应用服务接口自动生成约定式控制器（`options.ConventionalControllers.Create(...)`），Swagger UI 位于 `/doc`。`WebUI` 使用普通 ASP.NET MVC 控制器/视图和 Cookie 认证方案（`AppendRoomUser`），Swagger 位于 `/swagger`。`WebBlazor` 使用 BootstrapBlazor InteractiveServer 渲染。
- **响应包装：** 标记 `[WrapResult]` 的控制器会被 `ResultWrapperFilter` 和 `ResultExceptionFilter` 包装（这两个文件在 `Host/Filter` 和 `WebUI/Filter` 下各有一份重复副本）。被包装的接口始终返回 HTTP 200，响应体为 `WrapResult<T>` 包装结构（`Success`、`Code`、`Message`、`Data`、`TraceId`、`Timestamp`）；错误信息编码在响应体中。未标记 `[WrapResult]` 的控制器返回原始结果。

### 权限

权限常量位于 `NiuMa.Application.Contracts/Permissions/CorePermissions.cs`；权限定义在 `CorePermissionDefinitionProvider`；授权策略在 `NiuMaApplicationModule.ConfigureServices` 中配置；`UnifiedPermissionAuthorizationHandler` 通过 `IPermissionChecker` 校验逗号分隔的权限名。

### 配置

- 每个宿主都有 `appsettings.json`，包含 `ConnectionStrings:Default`、`Redis`，Host/WebUI 还包含 `RabbitMQ` 节。
- `CaiXin.NiuMa.Host` 额外绑定 `Configs/PrivateColud.json`（非可选，始终复制到输出）到 `PrivateColud` 选项类。
- `WebUI` 从 `Config/Serilog.json` 及 `Config/Serilog.{Environment}.json` 加载 Serilog 配置。
- 实体上存在多租户接口（`IMultiTenant`、`TenantId`），但 ABP 多租户功能未配置/未启用。

## 注意事项

- **工作目录很关键。** `Program.cs` 和 `CaiXinDbContextFactory` 使用 `Directory.GetCurrentDirectory()` 加载 `Config/`、`Configs/` 和 `appsettings.json`。请在各宿主自己的项目目录下运行（`dotnet run` / Visual Studio 即如此），否则启动会失败。
- **"Framework" 持久化工程依赖业务领域。** `Framework/CaiXin.EntityFrameworkCore` 引用了 `NiuMa/CaiXin.NiuMa.Domain`，并承载了全局 `CaiXinContext`、所有实体配置以及所有迁移。不要指望为每个模块新增独立 DbContext，应扩展这个全局上下文。
- **重复 / 死代码：** `NiuMa.Infrastructure/EntityConfigs/UserConfig.cs` 从未被应用；`Framework/CaiXin.Cap/CaiXinCapModule.cs` 是空的非 ABP 类；`NiuMa/BlazorApp1` 是模板。
- **CAP 被配置了两次**（EventBus 模块 + EF Core 模块），且包版本不一致（`CaiXin.EventBus` 中为 `8.3.2`，宿主/`CaiXin.Cap` 中为 `10.0.1`）。NuGet 会解析为较高版本，但编辑 CAP API 时需小心。
- **`CaiXinContext.OnConfiguring`** 无条件地把每条 SQL 输出到控制台，并开启敏感数据日志——在生产或性能优化时应移除或加保护。
- **`CaiXin.Domain.Shared` 在 `CaiXin.NiuMa.Domain.Shared.Response` 命名空间下声明响应类型**，因此 `ApiResult`/`WrapResult` 看起来属于 NiuMa，但实际上位于 Framework 工程中。
- 仓库仅使用 `master` 分支，提交信息均为泛化内容，没有可依赖的有意义历史。
