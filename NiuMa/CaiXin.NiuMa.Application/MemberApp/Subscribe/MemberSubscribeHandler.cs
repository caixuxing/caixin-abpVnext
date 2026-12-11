using CaiXin.NiuMa.Application.Abstractions.Storage;
using CaiXin.NiuMa.Application.Contracts.MemberApp.Eto;
using DotNetCore.CAP;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.Features;

namespace CaiXin.NiuMa.Application.MemberApp.Subscribe
{
    /// <summary>
    /// Cap 事件订阅
    /// </summary>
    /// <param name="_logger"></param>
    public class MemberSubscribeHandler(ILogger<MemberSubscribeHandler> _logger,IFileUploadService  fileUploadService) : ICapSubscribe, ITransientDependency
    {

        /// <summary>
        /// 订阅会员创建事件-初始化积分
        /// </summary>
        /// <param name="message"></param>
        /// <returns></returns>
        [NonAction]
        [CapSubscribe("sys.users.created", Group = "user-created-points-group")]
        public async Task<string> InitPoints(MemberRegistrationEtos message)
        {
            //await Task.Delay(3000);
            _logger.LogInformation($"用户信息:{message.Id}|{message.Coment},初始化积分：{100}点积分值");
            return "OK";
        }



        /// <summary>
        /// 订阅会员创建事件-上传默认头像照
        /// 
        /// 慢速的“上传头像”订阅者，为它单独设置并行度，例如 2 个线程
        /// </summary>
        /// <param name="message"></param>
        /// <returns></returns>
        [NonAction]
        [CapSubscribe("sys.users.created", Group = "user-created-headportrait-group",GroupConcurrent =2)]
        public async Task<string> UpHeadPortrait(MemberRegistrationEtos message)
        {
            _logger.LogInformation($"启动模拟上传头像：{message}");
            //await Task.Delay(3000);
            await fileUploadService.UploadImageAsync(null);
            _logger.LogInformation($"用户信息:{message.Id}|{message.Coment},模型上传一张头像已完成：{message}");
            return "OK";
        }
    }
}