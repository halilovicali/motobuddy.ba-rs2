namespace Motobuddy.Services.Services;

public sealed class ServiceException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static ServiceException Invalid(string message) => new(400, message);
    public static ServiceException Forbidden(string message) => new(403, message);
    public static ServiceException Missing(string message) => new(404, message);
    public static ServiceException Conflict(string message) => new(409, message);
}
