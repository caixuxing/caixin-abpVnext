using CaiXin.NiuMa.Application.Abstractions.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Volo.Abp.Content;
using Volo.Abp.DependencyInjection;

namespace CaiXin.NiuMa.Infrastructure.Storage
{
    public class FileUploadService : IFileUploadService, ITransientDependency
    {
        public Task<string> SaveAsync(Stream stream, string fileName, string contentType, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }

        public async Task<(bool success, string msg)> UploadImageAsync(IRemoteStreamContent file)
        {
            await Task.Delay(15000);

            return (true, "上传成功");
        }
    }
}
