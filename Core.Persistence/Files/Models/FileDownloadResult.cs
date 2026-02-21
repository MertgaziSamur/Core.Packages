namespace Core.Persistence.Files.Models;

public class FileDownloadResult : IDisposable
{
    public Stream FileStream { get; set; } = null!;
    public string FileName { get; set; } = null!;
    public string MimeType { get; set; } = null!;
    public long Size { get; set; }

    public void Dispose()
    {
        FileStream?.Dispose();
    }
}
