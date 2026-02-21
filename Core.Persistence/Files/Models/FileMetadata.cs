namespace Core.Persistence.Files.Models;

public class FileMetadata
{
    public string FileName { get; set; } = null!;
    public string FilePath { get; set; } = null!;
    public long Size { get; set; }
    public string Extension { get; set; } = null!;
    public string MimeType { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
