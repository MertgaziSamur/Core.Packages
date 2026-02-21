using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Core.CrossCuttingConcerns.Exceptions.HttpProblemDetails;

public class FileValidationProblemDetails : ProblemDetails
{
    public FileValidationProblemDetails()
    {
        Title = "File Validation Error";
        Detail = "One or more file validation errors occurred.";
        Status = StatusCodes.Status400BadRequest;
        Type = "https://example.com/probs/file-validation";
    }
}

