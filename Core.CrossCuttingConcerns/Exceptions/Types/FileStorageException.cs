namespace Core.CrossCuttingConcerns.Exceptions.Types;

public class FileStorageException : Exception
{
    public FileStorageException()
    {
    }

    public FileStorageException(string? message) : base(message)
    {
    }

    public FileStorageException(string? message, Exception? innerException) : base(message, innerException)
    {
    }
}

