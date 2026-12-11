using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Guids;

namespace CaiXin.NiuMa.Domain.Member
{
    public class UserManager : DomainService
    {
        private readonly IRepository<User, Guid> _userRepository;
        private readonly IGuidGenerator _guidGenerator;

        public UserManager(IRepository<User, Guid> userRepository, IGuidGenerator guidGenerator)
        {
            _userRepository = userRepository;
            _guidGenerator = guidGenerator;
        }

        /// <summary>
        /// 
        /// 创建会员
        /// 
        /// （唯一性校验 + 创建聚合根）是典型的领域业务规则
        /// </summary>
        /// <param name="name"></param>
        /// <param name="password"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public async Task<User> CreateAsync(string name, string password, CancellationToken cancellationToken = default)
        {
            await CheckNameNotExistsAsync(name, cancellationToken);
            return User.Create(_guidGenerator.Create(), name, password);
        }

        /// <summary>
        /// 验证用户名是否已经存在.
        /// </summary>
        /// <param name="name"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="BusinessException"></exception>
        private async Task CheckNameNotExistsAsync(string name, CancellationToken cancellationToken)
        {
            var exists = await _userRepository.AnyAsync(u => u.Name.Value == name, cancellationToken: cancellationToken);
            if (exists)
            {
                throw new BusinessException(message: $"用户名【{name}】已存在");
                    //.WithData("Name", name);
            }
        }
    }
}
