using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Volo.Abp.Content;

namespace CaiXin.NiuMa.Application.Abstractions.Storage
{
    public interface IFileUploadService
    {

        /// <summary>
        /// 上传图片
        /// </summary>
        /// <param name="file"></param>
        /// <returns></returns>
        Task<(bool success, string msg)> UploadImageAsync(IRemoteStreamContent file);



        Task<string> SaveAsync(Stream stream,string fileName,string contentType, CancellationToken cancellationToken = default);
    }
}
