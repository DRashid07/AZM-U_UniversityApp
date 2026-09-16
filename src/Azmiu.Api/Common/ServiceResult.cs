using Microsoft.AspNetCore.Mvc;

namespace Azmiu.Api.Common;

public enum ServiceStatus
{
    Ok,
    NotFound,
    Forbidden,
    Invalid
}

public sealed class ServiceResult<T>
{
    public ServiceStatus Status { get; private init; }
    public T? Value { get; private init; }
    public string? Error { get; private init; }

    public bool Succeeded => Status == ServiceStatus.Ok;

    public static ServiceResult<T> Ok(T value) => new() { Status = ServiceStatus.Ok, Value = value };
    public static ServiceResult<T> NotFound(string error = "Tapılmadı.") => new() { Status = ServiceStatus.NotFound, Error = error };
    public static ServiceResult<T> Forbidden(string error = "Bu əməliyyat üçün icazəniz yoxdur.") => new() { Status = ServiceStatus.Forbidden, Error = error };
    public static ServiceResult<T> Invalid(string error) => new() { Status = ServiceStatus.Invalid, Error = error };
}

public static class ServiceResultExtensions
{
    public static ActionResult ToActionResult<T>(this ServiceResult<T> result, ControllerBase controller) =>
        result.Status switch
        {
            ServiceStatus.Ok => controller.Ok(result.Value),
            ServiceStatus.NotFound => controller.NotFound(new { error = result.Error }),
            ServiceStatus.Forbidden => controller.StatusCode(StatusCodes.Status403Forbidden, new { error = result.Error }),
            _ => controller.BadRequest(new { error = result.Error })
        };
}
