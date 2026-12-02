namespace Otlob.Core.Exceptions
{
    // Thrown by services for expected failures; the API's exception handler turns them into problem-details responses.
    public class BadRequestException(string message) : Exception(message);

    public class NotFoundException(string message) : Exception(message);

    public class ConflictException(string message) : Exception(message);

    // The payment provider failed or rejected a request (returned as 502).
    public class PaymentGatewayException(string message, Exception? innerException = null) : Exception(message, innerException);
}
