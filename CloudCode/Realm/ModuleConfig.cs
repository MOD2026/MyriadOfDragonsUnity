using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Apis.Extensions;

namespace MyriadOfDragons.CloudCode.Realm;

public sealed class ModuleConfig : ICloudCodeSetup
{
    public void Setup(ICloudCodeConfig config) => config.AddGameApiClient();
}
