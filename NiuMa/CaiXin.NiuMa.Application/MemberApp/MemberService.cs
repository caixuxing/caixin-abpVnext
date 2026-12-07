//using CaiXin.EventBus;
using CaiXin.EventBus;
using CaiXin.NiuMa.Application.Contracts.MemberApp;
using CaiXin.NiuMa.Application.Contracts.MemberApp.Commands;
using CaiXin.NiuMa.Application.Contracts.MemberApp.Eto;
using CaiXin.NiuMa.Domain.Member;
using CaiXin.NiuMa.Domain.Shared.Response;
using DotNetCore.CAP;
using Volo.Abp;
using Volo.Abp.Guids;

namespace CaiXin.NiuMa.Application.MemberApp;


public class MemberService(ILocalEventBus localEventBus,
                       ICapPublisher distributedEventBus,
                       ICaiXinDistributedEventBus caiXinDistributedEventBus,
                       IUserRepository userRepository,
                       IGuidGenerator guidGenerator
                       )
    : ApplicationService, IMemberService
{


    public async Task<ApiResult<string>> CreateAsync(MemberRegistrationDto cmd, CancellationToken token)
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
        //发布分布式CAP事件
        //await distributedEventBus.PublishAsync("test", new MemberRegistrationEtos() { Id = 336, EventName = "test" });

        await caiXinDistributedEventBus.PublishAsync(new MemberRegistrationEtos() { Id = 336, EventName = "test" });

        return ApiResult<string>.Success(user.Id.ToString());

    }


}