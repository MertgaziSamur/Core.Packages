using Core.Persistence.Files.Enums;

namespace Core.Persistence.Files.Configuration;

public class FileStorageOptions
{
    public StorageType StorageType { get; set; } = StorageType.Local;
    public string BasePath { get; set; } = "wwwroot/Documents";
    public string? AzureConnectionString { get; set; }
    public string? AzureContainerName { get; set; }
    public bool EnsureDirectoryExists { get; set; } = true;
}
