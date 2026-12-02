namespace Otlob.API.Helpers
{
    // Turns exceptions into problem-details responses: service exceptions become 4xx/502, anything else a logged 500.
    public class GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var (statusCode, title) = exception switch
            {
                BadRequestException => (StatusCodes.Status400BadRequest, "Bad request"),
                NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
                ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
                PaymentGatewayException => (StatusCodes.Status502BadGateway, "Payment provider error"),
                _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred"),
            };

            string? detail = exception.Message;
            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

                // Don't leak internals outside development.
                if (!environment.IsDevelopment())
                    detail = null;
            }
            else if (statusCode == StatusCodes.Status502BadGateway)
            {
                logger.LogWarning(exception, "Payment provider error for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            }

            httpContext.Response.StatusCode = statusCode;
            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = { Status = statusCode, Title = title, Detail = detail },
            });
        }
    }
}
