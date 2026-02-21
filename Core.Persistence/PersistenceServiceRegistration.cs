using Core.Persistence.Files.Abstractions;
using Core.Persistence.Files.Configuration;
using Core.Persistence.Files.Enums;
using Core.Persistence.Files.Implementations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Persistence;

public static class PersistenceServiceRegistration
{
    public static IServiceCollection AddFileRepository(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var configSection = configuration.GetSection("FileStorage");
        var options = new FileStorageOptions();
        configSection.Bind(options);
        
        services.Configure<FileStorageOptions>(configSection);

        return AddFileRepositoryInternal(services, options);
    }

    public static IServiceCollection AddFileRepository(
        this IServiceCollection services,
        Action<FileStorageOptions> configureOptions)
    {
        var options = new FileStorageOptions();
        configureOptions(options);
        
        services.Configure(configureOptions);

        return AddFileRepositoryInternal(services, options);
    }

    public static IServiceCollection AddLocalFileStorage(
        this IServiceCollection services,
        string basePath = "wwwroot/uploads")
    {
        services.Configure<FileStorageOptions>(options =>
        {
            options.StorageType = StorageType.Local;
            options.BasePath = basePath;
            options.EnsureDirectoryExists = true;
        });

        services.AddScoped<IFileStorage, LocalFileStorage>();
        services.AddScoped<IFileRepository, FileRepositoryBase>();

        return services;
    }

    public static IServiceCollection AddAzureBlobFileStorage(
        this IServiceCollection services,
        string connectionString,
        string containerName)
    {
        services.Configure<FileStorageOptions>(options =>
        {
            options.StorageType = StorageType.AzureBlob;
            options.AzureConnectionString = connectionString;
            options.AzureContainerName = containerName;
        });

        services.AddScoped<IFileStorage, AzureBlobFileStorage>();
        services.AddScoped<IFileRepository, FileRepositoryBase>();

        return services;
    }

    private static IServiceCollection AddFileRepositoryInternal(
        IServiceCollection services,
        FileStorageOptions options)
    {
        switch (options.StorageType)
        {
            case StorageType.Local:
                services.AddScoped<IFileStorage, LocalFileStorage>();
                break;

            case StorageType.AzureBlob:
                if (string.IsNullOrEmpty(options.AzureConnectionString) || 
                    string.IsNullOrEmpty(options.AzureContainerName))
                {
                    throw new ArgumentException(
                        "Azure connection string and container name are required for AzureBlob storage type");
                }
                services.AddScoped<IFileStorage, AzureBlobFileStorage>();
                break;

            default:
                throw new ArgumentException($"Unsupported storage type: {options.StorageType}");
        }

        services.AddScoped<IFileRepository, FileRepositoryBase>();

        return services;
    }
}
