using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CaiXin.NiuMa.Application.Abstractions.Notifications
{

    //第三方服务接口，对内使用的接口指定定义在Abstractions 目录中。
    //像这么公用的短信服务，就直接将移到Framework 中。其它服务在引入的时候复用就好了。 如果又问题可以重新实现 覆盖原来的方法。
    //如果是对外暴露的服务接口请直接定义在 *.Application.Contracts层下面。
    internal interface ISmsSender
    {
    }
}
