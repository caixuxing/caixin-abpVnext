//using CaiXin.EventBus;
using CaiXin.EntityFrameworkCore;
using CaiXin.EventBus.Implements;
using CaiXin.NiuMa.Application.Abstractions.Storage;
using CaiXin.NiuMa.Application.Contracts.MemberApp;
using CaiXin.NiuMa.Application.Contracts.MemberApp.Commands;
using CaiXin.NiuMa.Application.Contracts.MemberApp.Eto;
using CaiXin.NiuMa.Domain.Member;
using CaiXin.NiuMa.Domain.Shared.Response;
using DotNetCore.CAP;
using Volo.Abp;
using Volo.Abp.Guids;

namespace CaiXin.NiuMa.Application.MemberApp;


[UnitOfWork]
public class MemberService(ILocalEventBus localEventBus,
                       IUserRepository userRepository,
                       IGuidGenerator guidGenerator,
                       ICapPublisher capPublisher,
                       IFileUploadService uploadService
                       )
    : CrudAppService<User, MemberRegistrationVo, Guid>(userRepository), IMemberService
{

    public async Task<ApiResult<string>> DemoCreateAsync(MemberRegistrationDto cmd, CancellationToken token)
    {

        ArgumentNullException.ThrowIfNull(cmd);

        // 1. 前置校验 + 唯一性（配合数据库唯一索引兜底）
        if (await userRepository.AnyAsync(u => u.Name.Value == cmd.Name, cancellationToken: token))
            throw new BusinessException("用户名已存在").WithData("Name", cmd.Name);

        // 2. 密码来源明确，禁止硬编码
        var user = User.Create(guidGenerator.Create(), cmd.Name, "123456"); // 建议用 IPasswordHasher

        // 3. 先落库（autoSave），再由 UoW 统一提交
        await userRepository.InsertAsync(user, autoSave: true, cancellationToken: token);

        // 4. 用真实数据，且等 UoW 提交后再发事件
        await localEventBus.PublishAsync(new MemberRegistrationEto(1, 1136, "15580808032", 100),  // ETO 改为 Guid
                                         onUnitOfWorkComplete: true);

        //模拟上传图片，也可以拆分利用CAP 分布式事件来处理, 提高接口的响应能力 增加吞吐量。
        var (success,msg)=await uploadService.UploadImageAsync(null);

        return ApiResult<string>.Success(user.Id.ToString());

    }


    /// <summary>
    /// 创建会员。
    ///
    /// 事务设计：
    /// 1. 禁用 ABP 自动 UOW 拦截器，避免与手动创建的 UOW 冲突。
    /// 2. 手动创建一个非事务型 ABP UOW。
    /// 3. 使用 CAP 的 EF Core 事务扩展开启数据库事务。
    /// 4. 业务数据与 CAP 消息记录参与同一个数据库事务。
    /// 5. 先完成 ABP UOW 的持久化操作，再由 CAP 事务统一提交。
    /// </summary>
    [UnitOfWork(IsDisabled = true)]
    public async Task<ApiResult<string>> CreateUserAsync(
        MemberRegistrationDto cmd,
        CancellationToken token)
    {
        // 1. 参数校验
        ArgumentNullException.ThrowIfNull(cmd);

        // 2. 手动创建 ABP UOW
        //
        // IsTransactional = false：
        // 告诉 ABP 不要自动创建数据库事务。
        //
        // 为什么？
        // 因为接下来我们要使用 CAP 的 BeginTransaction 扩展
        // 创建真正的数据库事务。
        //
        // 如果 ABP 自己先开启一个事务，
        // CAP 又单独开启一个事务，就可能产生两个独立事务，
        // 无法保证业务数据与 CAP 消息的一致性。
        //
        // requiresNew = true：
        // 强制创建一个新的 UOW，不加入外部已有的 UOW。
        // 避免外层事务干扰当前 CAP 事务。
        using var uow = UnitOfWorkManager.Begin(new AbpUnitOfWorkOptions { IsTransactional = false }, requiresNew: true);

        // 3. 获取当前 ABP UOW 管理的业务 DbContext
        //
        // 这里不能随便 new 一个 DbContext。
        // 必须使用当前 UOW 管理的 DbContext，
        // 确保后面的 Repository 操作与当前数据库事务关联。
        var dbContext = await userRepository.GetDbContextAsync();

        // 4. 开启 CAP 数据库事务
        //
        // BeginTransactionAsync(capPublisher, false, token)
        //
        // capPublisher：
        // 将 CAP 发布器关联到当前数据库事务。
        //
        // autoCommit = false：
        // 不自动提交事务，由我们在最后手动 CommitAsync。
        //
        // 这样业务数据和 CAP 消息记录才能在同一个事务中提交。
        await using var transaction = await dbContext.Database.BeginTransactionAsync(capPublisher, autoCommit: false, cancellationToken: token);
        try
        {
            // 5. 检查用户名是否已经存在
            //
            // 这里的查询也放在当前 UOW 和数据库事务中。
            //
            // 注意：
            // 该检查不能完全避免并发情况下的重复注册，
            // 数据库仍然需要建立用户名唯一索引。
            if (await userRepository.AnyAsync(u => u.Name.Value == cmd.Name, cancellationToken: token))
            {
                throw new BusinessException("用户名已存在").WithData("Name", cmd.Name);
            }

            // 6. 创建领域聚合根
            //
            // 业务对象的创建由领域模型负责。
            // Application 层不直接操作数据库实体。
            var user = User.Create(guidGenerator.Create(), cmd.Name, "123456");

            // 7. 将用户聚合根加入 EF Core 持久化上下文
            //
            // 这里没有指定 autoSave: true。
            // 数据首先进入 EF Core 的 ChangeTracker。
            // 后面由 ABP UOW 的 CompleteAsync 执行保存。
            await userRepository.InsertAsync(user);

            // 8. 发布分布式集成事件
            //
            // 注意：这里不是直接向 RabbitMQ 发送消息。
            //
            // CAP 会将待发布消息持久化到 CAP 消息表，
            // 并关联到上面开启的数据库事务。
            //
            // 此时数据库事务还没有提交。
            // 因此消息还不能被认为已经完成可靠投递。
            await capPublisher.PublishAsync(
                "sys.users.created",
                new MemberRegistrationEtos
                {
                    Id = 336,
                    EventName = "test"
                });

            // 9. 完成 ABP UOW
            //
            // 执行 ABP UOW 的保存及完成操作。
            //
            // 包括：
            // - EF Core SaveChanges
            // - UOW 内部的完成流程
            //
            // 由于当前 UOW 是 IsTransactional = false，
            // ABP 不会再创建一个独立的数据库事务。
            //
            // 注意：
            // 此时 CAP 创建的数据库事务仍然处于未提交状态。
            await uow.CompleteAsync();

            // 10. 最终提交 CAP 数据库事务
            //
            // 只有执行到这里，数据库事务才真正提交。
            //
            // 前面的业务数据和 CAP 消息记录，
            // 必须已经加入同一个 DbTransaction。
            //
            // 如果前面任何一步发生异常，
            // 都不会执行到这里。
            await transaction.CommitAsync();

            // 11. 返回创建结果
            return ApiResult<string>.Success(user.Id.ToString());
        }
        catch
        {
            // 12. 发生异常时回滚数据库事务
            //
            // 业务数据回滚。
            // CAP 消息记录回滚。
            //
            // 注意：这里的原子性成立的前提是，
            // 两者确实使用同一个 DbConnection 和 DbTransaction。
            await transaction.RollbackAsync();

            // 将异常继续抛出，交给 ABP 上层异常处理机制。
            throw;
        }
    }



}