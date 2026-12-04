using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Domain.Settings;
using Nimbus.Infrastructure.Services.Interfaces;
using Nimbus.Infrastructure.Storage;

namespace Nimbus.Infrastructure.Services;

public class ServiceManager : IServiceManager
{
    private readonly Lazy<IFileObjectService> _fileObjectService;

    public ServiceManager(
        IRepositoryManager repositoryManager,
        IObjectStorage objectStorage,
        IOptions<MinioSettings> minioSettings,
        IOptions<UploadSettings> uploadSettings,
        ILoggerFactory loggerFactory)
    {
        _fileObjectService = new Lazy<IFileObjectService>(() => new FileObjectService(
            repositoryManager,
            objectStorage,
            minioSettings.Value,
            uploadSettings.Value,
            loggerFactory.CreateLogger<FileObjectService>()));
    }

    public IFileObjectService FileObject => _fileObjectService.Value;
}
