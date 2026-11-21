namespace Quiniela.Mvc.Services;

internal sealed class ApiConnectionException(int statusCode, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public int StatusCode { get; } = statusCode;
}
