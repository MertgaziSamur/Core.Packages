using Core.CrossCuttingConcerns.Exceptions.Types;
using Core.Persistence.Files.Abstractions;
using Core.Persistence.Files.Enums;
using Core.Persistence.Files.Extensions;
using Core.Persistence.Files.Models;

namespace Core.Persistence.Files.Implementations;

public class FileRepositoryBase : IFileRepository
{
    private readonly IFileStorage _fileStorage;

    public FileRepositoryBase(IFileStorage fileStorage)
    {
        _fileStorage = fileStorage;
    }

    public async Task<FileUploadResult> UploadAsync(
        Stream fileStream, 
        string fileName, 
        DocumentTypeEnum documentType, 
        CancellationToken cancellationToken = default)
    {
        ValidateFileStream(fileStream);
        ValidateFileName(fileName);
        ValidateDocumentType(fileName, documentType);

        return await _fileStorage.UploadAsync(fileStream, fileName, documentType, cancellationToken);
    }

    public async Task<FileDownloadResult> DownloadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ValidateFilePath(filePath);

        return await _fileStorage.DownloadAsync(filePath, cancellationToken);
    }

    public async Task<bool> DeleteAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ValidateFilePath(filePath);

        return await _fileStorage.DeleteAsync(filePath, cancellationToken);
    }

    public async Task<FileMetadata?> GetFileInfoAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ValidateFilePath(filePath);

        return await _fileStorage.GetFileInfoAsync(filePath, cancellationToken);
    }

    public async Task<bool> ExistsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ValidateFilePath(filePath);

        return await _fileStorage.ExistsAsync(filePath, cancellationToken);
    }

    private void ValidateFileStream(Stream fileStream)
    {
        if (fileStream == null)
        {
            throw new FileValidationException("File stream cannot be null");
        }

        if (!fileStream.CanRead)
        {
            throw new FileValidationException("File stream must be readable");
        }

        if (fileStream.Length == 0)
        {
            throw new FileValidationException("File stream cannot be empty");
        }
    }

    private void ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new FileValidationException("File name cannot be empty");
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        if (fileName.IndexOfAny(invalidChars) >= 0)
        {
            throw new FileValidationException($"File name contains invalid characters: {fileName}");
        }
    }

    private void ValidateFilePath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new FileValidationException("File path cannot be empty");
        }
    }

    private void ValidateDocumentType(string fileName, DocumentTypeEnum documentType)
    {
        var extension = Path.GetExtension(fileName);
        
        if (string.IsNullOrEmpty(extension))
        {
            throw new FileValidationException("File must have an extension");
        }

        if (!FileExtensions.IsValidDocumentType(extension, documentType))
        {
            throw new FileValidationException(
                $"File extension '{extension}' does not match the expected document type '{documentType}'");
        }
    }
}
