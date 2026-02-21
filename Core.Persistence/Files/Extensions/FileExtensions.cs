using Core.Persistence.Files.Enums;

namespace Core.Persistence.Files.Extensions;

public static class FileExtensions
{
    private static readonly Dictionary<string, string> MimeTypes = new()
    {
        { ".jpg", "image/jpeg" },
        { ".jpeg", "image/jpeg" },
        { ".png", "image/png" },
        { ".pdf", "application/pdf" },
        { ".xml", "application/xml" }
    };

    private static readonly Dictionary<string, DocumentTypeEnum> ExtensionToDocumentType = new()
    {
        { ".jpg", DocumentTypeEnum.JPG },
        { ".jpeg", DocumentTypeEnum.JPEG },
        { ".png", DocumentTypeEnum.PNG },
        { ".pdf", DocumentTypeEnum.PDF },
        { ".xml", DocumentTypeEnum.XML }
    };

    public static string GetMimeType(string extension)
    {
        if (string.IsNullOrEmpty(extension))
            return "application/octet-stream";

        extension = extension.ToLowerInvariant();
        if (!extension.StartsWith("."))
            extension = "." + extension;

        return MimeTypes.TryGetValue(extension, out var mimeType) 
            ? mimeType 
            : "application/octet-stream";
    }

    public static DocumentTypeEnum? GetDocumentTypeFromExtension(string extension)
    {
        if (string.IsNullOrEmpty(extension))
            return null;

        extension = extension.ToLowerInvariant();
        if (!extension.StartsWith("."))
            extension = "." + extension;

        return ExtensionToDocumentType.TryGetValue(extension, out var documentType) 
            ? documentType 
            : null;
    }

    public static bool IsValidDocumentType(string extension, DocumentTypeEnum expectedType)
    {
        var actualType = GetDocumentTypeFromExtension(extension);
        return actualType.HasValue && actualType.Value == expectedType;
    }

    public static string GenerateUniqueFileName(string originalFileName)
    {
        var extension = Path.GetExtension(originalFileName);
        var guid = Guid.NewGuid();
        return $"{guid}{extension}";
    }

    public static string GetExtensionFromDocumentType(DocumentTypeEnum documentType)
    {
        return documentType switch
        {
            DocumentTypeEnum.JPG => ".jpg",
            DocumentTypeEnum.JPEG => ".jpeg",
            DocumentTypeEnum.PNG => ".png",
            DocumentTypeEnum.PDF => ".pdf",
            DocumentTypeEnum.XML => ".xml",
            _ => throw new ArgumentException($"Unknown document type: {documentType}")
        };
    }
}
