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
using Microsoft.AspNetCore.Identity;
using Volo.Abp;
using Volo.Abp.Guids;

namespace CaiXin.NiuMa.Application.MemberApp;


/// <summary>
/// 
/// </summary>
/// <param name="localEventBus"></param>
/// <param name="userRepository"></param>
/// <param name="guidGenerator"></param>
/// <param name="capPublisher"></param>
/// <param name="uploadService"></param>
/// <param name="userManager"></param>
//[UnitOfWork]
public class MemberAppService(ILocalEventBus localEventBus,
                       IUserRepository userRepository,
                       IGuidGenerator guidGenerator,
                       ICapPublisher capPublisher,
                       IFileUploadService uploadService,
                       UserManager userManager
                       )
    : CrudAppService<User, MemberRegistrationVo, Guid>(userRepository), IMemberAppService
{

    /// <summary>
    /// 333
    /// </summary>
    /// <param name="cmd"></param>
    /// <param name="token"></param>
    /// <returns></returns>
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


    
    [UnitOfWork(IsDisabled = true)]
    public virtual async Task<ApiResult<string>> CreateUserAsync( MemberRegistrationDto cmd,CancellationToken token)
    {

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
        ArgumentNullException.ThrowIfNull(cmd);
        using var uow = UnitOfWorkManager.Begin(new AbpUnitOfWorkOptions { IsTransactional = false }, requiresNew: true);
        var dbContext = await userRepository.GetDbContextAsync();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(capPublisher, autoCommit: false, cancellationToken: token);
        try
        {
            //创建会员用户聚合
           var user= await userManager.CreateAsync(cmd.Name, "123456", token);
            //会员用户信息通过聚合仓储存储
            await userRepository.InsertAsync(user);
            //发布会员创建事件
            await capPublisher.PublishAsync("sys.users.created", new MemberRegistrationEtos{ Id = user.Id, Coment = user.Name.Value });
            //提交工作单元
            await uow.CompleteAsync();
            //事务提交
            await transaction.CommitAsync();
            return ApiResult<string>.Success(user.Id.ToString());
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

}