namespace Otlob.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public abstract class BaseApiController : ControllerBase
    {
        // Used to turn stored relative image paths (e.g. "images/products/x.svg") into absolute URLs.
        protected string BaseUrl => $"{Request.Scheme}://{Request.Host}{Request.PathBase}";

        // Set when the request carries a valid token, including on endpoints that don't require one.
        protected string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);
        protected string CurrentUserEmail => User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        protected string CurrentUserDisplayName => User.FindFirstValue(ClaimTypes.GivenName) ?? string.Empty;

        protected ActionResult ProblemResult(int statusCode, string detail)
            => Problem(detail: detail, statusCode: statusCode);
    }
}
