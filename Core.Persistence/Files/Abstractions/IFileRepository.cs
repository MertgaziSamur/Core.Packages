using Core.Persistence.Files.Enums;
using Core.Persistence.Files.Models;

namespace Core.Persistence.Files.Abstractions;

public interface IFileRepository
{
    Task<FileUploadResult> UploadAsync(
        Stream fileStream, 
        string fileName, 
        DocumentTypeEnum documentType, 
        CancellationToken cancellationToken = default);

    Task<FileDownloadResult> DownloadAsync(
        string filePath, 
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        string filePath, 
        CancellationToken cancellationToken = default);

    Task<FileMetadata?> GetFileInfoAsync(
        string filePath, 
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string filePath, 
        CancellationToken cancellationToken = default);
}

