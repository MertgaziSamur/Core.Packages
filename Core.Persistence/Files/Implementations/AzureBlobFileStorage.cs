using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Core.CrossCuttingConcerns.Exceptions.Types;
using Core.Persistence.Files.Abstractions;
using Core.Persistence.Files.Configuration;
using Core.Persistence.Files.Enums;
using Core.Persistence.Files.Extensions;
using Core.Persistence.Files.Models;
using Microsoft.Extensions.Options;

namespace Core.Persistence.Files.Implementations;

public class AzureBlobFileStorage : IFileStorage
{
    private readonly FileStorageOptions _options;
    private readonly BlobContainerClient _containerClient;

    public AzureBlobFileStorage(IOptions<FileStorageOptions> options)
    {
        _options = options.Value;

        if (string.IsNullOrEmpty(_options.AzureConnectionString))
        {
            throw new ArgumentException("Azure connection string is required for AzureBlobFileStorage");
        }

        if (string.IsNullOrEmpty(_options.AzureContainerName))
        {
            throw new ArgumentException("Azure container name is required for AzureBlobFileStorage");
        }

        var blobServiceClient = new BlobServiceClient(_options.AzureConnectionString);
        _containerClient = blobServiceClient.GetBlobContainerClient(_options.AzureContainerName);
        
        _containerClient.CreateIfNotExists();
    }

    public async Task<FileUploadResult> UploadAsync(
        Stream fileStream, 
        string fileName, 
        DocumentTypeEnum documentType, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            var extension = Path.GetExtension(fileName);
            
            if (!FileExtensions.IsValidDocumentType(extension, documentType))
            {
                throw new FileValidationException(
                    $"File extension '{extension}' does not match expected document type '{documentType}'");
            }

            var uniqueFileName = FileExtensions.GenerateUniqueFileName(fileName);
            var blobClient = _containerClient.GetBlobClient(uniqueFileName);

            var blobHttpHeaders = new BlobHttpHeaders
            {
                ContentType = FileExtensions.GetMimeType(extension)
            };

            var metadata = new Dictionary<string, string>
            {
                { "OriginalFileName", fileName },
                { "UploadedAt", DateTime.UtcNow.ToString("O") }
            };

            fileStream.Position = 0;
            var uploadResult = await blobClient.UploadAsync(
                fileStream, 
                new BlobUploadOptions
                {
                    HttpHeaders = blobHttpHeaders,
                    Metadata = metadata
                }, 
                cancellationToken);

            var properties = await blobClient.GetPropertiesAsync(cancellationToken: cancellationToken);

            return new FileUploadResult
            {
                FileName = uniqueFileName,
                FilePath = blobClient.Uri.ToString(),
                OriginalFileName = fileName,
                Size = properties.Value.ContentLength,
                Extension = extension,
                MimeType = FileExtensions.GetMimeType(extension),
                UploadedAt = DateTime.UtcNow
            };
        }
        catch (FileValidationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to upload file to Azure Blob Storage", ex);
        }
    }

    public async Task<FileDownloadResult> DownloadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var blobName = GetBlobNameFromPath(filePath);
            var blobClient = _containerClient.GetBlobClient(blobName);

            if (!await blobClient.ExistsAsync(cancellationToken))
            {
                throw new FileStorageException($"File not found: {filePath}");
            }

            var download = await blobClient.DownloadAsync(cancellationToken);
            var properties = await blobClient.GetPropertiesAsync(cancellationToken: cancellationToken);

            return new FileDownloadResult
            {
                FileStream = download.Value.Content,
                FileName = blobName,
                MimeType = properties.Value.ContentType,
                Size = properties.Value.ContentLength
            };
        }
        catch (FileStorageException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to download file from Azure Blob Storage", ex);
        }
    }

    public async Task<bool> DeleteAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var blobName = GetBlobNameFromPath(filePath);
            var blobClient = _containerClient.GetBlobClient(blobName);

            var result = await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
            return result.Value;
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to delete file from Azure Blob Storage", ex);
        }
    }

    public async Task<FileMetadata?> GetFileInfoAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var blobName = GetBlobNameFromPath(filePath);
            var blobClient = _containerClient.GetBlobClient(blobName);

            if (!await blobClient.ExistsAsync(cancellationToken))
            {
                return null;
            }

            var properties = await blobClient.GetPropertiesAsync(cancellationToken: cancellationToken);
            var extension = Path.GetExtension(blobName);

            return new FileMetadata
            {
                FileName = blobName,
                FilePath = blobClient.Uri.ToString(),
                Size = properties.Value.ContentLength,
                Extension = extension,
                MimeType = properties.Value.ContentType,
                CreatedAt = properties.Value.CreatedOn.UtcDateTime,
                ModifiedAt = properties.Value.LastModified.UtcDateTime
            };
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to get file info from Azure Blob Storage", ex);
        }
    }

    public async Task<bool> ExistsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var blobName = GetBlobNameFromPath(filePath);
            var blobClient = _containerClient.GetBlobClient(blobName);

            return await blobClient.ExistsAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to check file existence in Azure Blob Storage", ex);
        }
    }

    private string GetBlobNameFromPath(string filePath)
    {
        if (Uri.TryCreate(filePath, UriKind.Absolute, out var uri))
        {
            return Path.GetFileName(uri.LocalPath);
        }

        return Path.GetFileName(filePath);
    }
}
