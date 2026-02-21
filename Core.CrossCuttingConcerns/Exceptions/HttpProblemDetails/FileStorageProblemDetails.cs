using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Core.CrossCuttingConcerns.Exceptions.HttpProblemDetails;

public class FileStorageProblemDetails : ProblemDetails
{
    public FileStorageProblemDetails()
    {
        Title = "File Storage Error";
        Detail = "A file storage operation error occurred.";
        Status = StatusCodes.Status500InternalServerError;
        Type = "https://example.com/probs/file-storage";
    }
}

