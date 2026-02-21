using Core.CrossCuttingConcerns.Exceptions.Types;
using Core.Persistence.Files.Abstractions;
using Core.Persistence.Files.Configuration;
using Core.Persistence.Files.Enums;
using Core.Persistence.Files.Extensions;
using Core.Persistence.Files.Models;
using Microsoft.Extensions.Options;

namespace Core.Persistence.Files.Implementations;

public class LocalFileStorage : IFileStorage
{
    private readonly FileStorageOptions _options;

    public LocalFileStorage(IOptions<FileStorageOptions> options)
    {
        _options = options.Value;
        
        if (_options.EnsureDirectoryExists)
        {
            EnsureDirectoryExists(_options.BasePath);
        }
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
            var fullPath = Path.Combine(_options.BasePath, uniqueFileName);
            
            EnsureDirectoryExists(Path.GetDirectoryName(fullPath)!);

            await using var fileStreamOutput = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
            await fileStream.CopyToAsync(fileStreamOutput, cancellationToken);
            
            var fileInfo = new FileInfo(fullPath);
            var relativePath = GetRelativePath(fullPath);

            return new FileUploadResult
            {
                FileName = uniqueFileName,
                FilePath = relativePath,
                OriginalFileName = fileName,
                Size = fileInfo.Length,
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
            throw new FileStorageException("Failed to upload file to local storage", ex);
        }
    }

    public async Task<FileDownloadResult> DownloadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = GetFullPath(filePath);

            if (!File.Exists(fullPath))
            {
                throw new FileStorageException($"File not found: {filePath}");
            }

            var fileInfo = new FileInfo(fullPath);
            var fileStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);

            return await Task.FromResult(new FileDownloadResult
            {
                FileStream = fileStream,
                FileName = fileInfo.Name,
                MimeType = FileExtensions.GetMimeType(fileInfo.Extension),
                Size = fileInfo.Length
            });
        }
        catch (FileStorageException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to download file from local storage", ex);
        }
    }

    public Task<bool> DeleteAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = GetFullPath(filePath);

            if (!File.Exists(fullPath))
            {
                return Task.FromResult(false);
            }

            File.Delete(fullPath);
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to delete file from local storage", ex);
        }
    }

    public Task<FileMetadata?> GetFileInfoAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = GetFullPath(filePath);

            if (!File.Exists(fullPath))
            {
                return Task.FromResult<FileMetadata?>(null);
            }

            var fileInfo = new FileInfo(fullPath);

            return Task.FromResult<FileMetadata?>(new FileMetadata
            {
                FileName = fileInfo.Name,
                FilePath = GetRelativePath(fullPath),
                Size = fileInfo.Length,
                Extension = fileInfo.Extension,
                MimeType = FileExtensions.GetMimeType(fileInfo.Extension),
                CreatedAt = fileInfo.CreationTimeUtc,
                ModifiedAt = fileInfo.LastWriteTimeUtc
            });
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to get file info from local storage", ex);
        }
    }

    public Task<bool> ExistsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = GetFullPath(filePath);
            return Task.FromResult(File.Exists(fullPath));
        }
        catch (Exception ex)
        {
            throw new FileStorageException("Failed to check file existence in local storage", ex);
        }
    }

    private void EnsureDirectoryExists(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            Directory.CreateDirectory(directoryPath);
        }
    }

    private string GetFullPath(string relativePath)
    {
        if (Path.IsPathRooted(relativePath))
        {
            return relativePath;
        }

        // Remove leading slash if exists
        relativePath = relativePath.TrimStart('/', '\\');
        
        return Path.Combine(_options.BasePath, relativePath);
    }

    private string GetRelativePath(string fullPath)
    {
        var basePath = Path.GetFullPath(_options.BasePath);
        fullPath = Path.GetFullPath(fullPath);

        if (fullPath.StartsWith(basePath, StringComparison.OrdinalIgnoreCase))
        {
            var relativePath = fullPath.Substring(basePath.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return "/" + relativePath.Replace(Path.DirectorySeparatorChar, '/');
        }

        return fullPath;
    }
}
