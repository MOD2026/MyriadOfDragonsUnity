using Unity.Services.CloudCode.Apis.Extensions;
using Unity.Services.CloudCode.Core;
namespace MyriadOfDragons.CloudCode.Account;
public sealed class ModuleConfig : ICloudCodeSetup { public void Setup(ICloudCodeConfig config) => config.AddGameApiClient(); }
