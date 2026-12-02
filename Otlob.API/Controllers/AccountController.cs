namespace Otlob.API.Controllers
{
    public class AccountController(
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        TokenService tokenService,
        AccountEmails accountEmails) : BaseApiController
    {
        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("login")]
        public async Task<ActionResult<UserDto>> Login(LoginDto loginDto)
        {
            var user = await userManager.FindByEmailAsync(loginDto.Email);
            if (user is null)
                return ProblemResult(StatusCodes.Status401Unauthorized, "Invalid email or password");

            // Counts failed attempts and locks the account for a while after too many.
            var result = await signInManager.CheckPasswordSignInAsync(user, loginDto.Password, lockoutOnFailure: true);

            if (result.IsLockedOut)
                return ProblemResult(StatusCodes.Status401Unauthorized, "Too many failed attempts. Try again in a few minutes.");

            if (result.IsNotAllowed)
                return ProblemResult(StatusCodes.Status403Forbidden, "Confirm your email address before signing in.");

            if (!result.Succeeded)
                return ProblemResult(StatusCodes.Status401Unauthorized, "Invalid email or password");

            return Ok(await CreateUserDtoAsync(user));
        }

        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("register")]
        public async Task<ActionResult<UserDto>> Register(RegisterDto registerDto)
        {
            if (await userManager.FindByEmailAsync(registerDto.Email) is not null)
            {
                ModelState.AddModelError(nameof(RegisterDto.Email), "This email address is already registered.");
                return ValidationProblem();
            }

            var user = new AppUser
            {
                DisplayName = registerDto.DisplayName.Trim(),
                Email = registerDto.Email,
                UserName = registerDto.Email,
            };

            var result = await userManager.CreateAsync(user, registerDto.Password);
            if (!result.Succeeded)
                return IdentityValidationProblem(result);

            await accountEmails.SendEmailConfirmationAsync(user);

            // When confirmed emails are required, the user can't sign in yet.
            if (signInManager.Options.SignIn.RequireConfirmedEmail)
                return StatusCode(StatusCodes.Status201Created, new CurrentUserDto { Email = user.Email!, DisplayName = user.DisplayName });

            return Ok(await CreateUserDtoAsync(user));
        }

        // Exchanges a refresh token for a new access token and refresh token. The old refresh token stops working.
        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("refresh")]
        public async Task<ActionResult<UserDto>> Refresh(RefreshTokenDto dto)
        {
            var refreshed = await tokenService.RefreshAsync(dto.RefreshToken);
            if (refreshed is null)
                return ProblemResult(StatusCodes.Status401Unauthorized, "Your session has expired. Sign in again.");

            var (user, tokens) = refreshed.Value;
            return Ok(await ToUserDtoAsync(user, tokens));
        }

        // Signs out this device by revoking its refresh token. The access token stays valid until it expires.
        [HttpPost("logout")]
        public async Task<IActionResult> Logout(RefreshTokenDto dto)
        {
            await tokenService.RevokeAsync(dto.RefreshToken);
            return NoContent();
        }

        [Authorize]
        [HttpGet]
        public async Task<ActionResult<CurrentUserDto>> GetCurrentUser()
        {
            var user = await userManager.GetUserAsync(User);
            if (user is null) return Unauthorized();

            return Ok(new CurrentUserDto
            {
                Email = user.Email ?? string.Empty,
                DisplayName = user.DisplayName,
                EmailConfirmed = user.EmailConfirmed,
                Roles = (await userManager.GetRolesAsync(user)).ToList(),
                OrdersCount = user.OrdersCount,
                TotalSpent = user.TotalSpent,
                LastOrderDate = user.LastOrderDate,
            });
        }

        [HttpGet("emailexists")]
        public async Task<ActionResult<bool>> EmailExists([FromQuery, Required, EmailAddress] string email)
            => await userManager.FindByEmailAsync(email) is not null;

        [Authorize]
        [HttpGet("address")]
        public async Task<ActionResult<AddressDto>> GetAddress()
        {
            var user = await FindCurrentUserWithAddressAsync();
            if (user is null) return Unauthorized();

            if (user.Address is null)
                return ProblemResult(StatusCodes.Status404NotFound, "No address saved yet.");

            return Ok(user.Address.ToDto());
        }

        [Authorize]
        [HttpPut("address")]
        public async Task<ActionResult<AddressDto>> UpdateAddress(AddressDto addressDto)
        {
            var user = await FindCurrentUserWithAddressAsync();
            if (user is null) return Unauthorized();

            user.Address ??= new Address();
            addressDto.Apply(user.Address);

            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return IdentityValidationProblem(result);

            return Ok(user.Address.ToDto());
        }

        // Changes the password and signs out every other device. Returns fresh tokens for this one.
        [Authorize]
        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("change-password")]
        public async Task<ActionResult<UserDto>> ChangePassword(ChangePasswordDto dto)
        {
            var user = await userManager.GetUserAsync(User);
            if (user is null) return Unauthorized();

            var result = await userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
            if (!result.Succeeded)
                return IdentityValidationProblem(result);

            await tokenService.RevokeAllAsync(user.Id);
            return Ok(await CreateUserDtoAsync(user));
        }

        // Always returns 204, so the response doesn't reveal whether the email is registered.
        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordDto dto)
        {
            var user = await userManager.FindByEmailAsync(dto.Email);
            if (user is not null)
                await accountEmails.SendPasswordResetAsync(user);

            return NoContent();
        }

        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(ResetPasswordDto dto)
        {
            const string invalidLink = "This reset link is invalid or has expired. Ask for a new one.";

            var user = await userManager.FindByEmailAsync(dto.Email);
            var token = AccountEmails.DecodeToken(dto.Token);
            if (user is null || token is null)
                return ProblemResult(StatusCodes.Status400BadRequest, invalidLink);

            var result = await userManager.ResetPasswordAsync(user, token, dto.NewPassword);
            if (!result.Succeeded)
            {
                return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
                    ? ProblemResult(StatusCodes.Status400BadRequest, invalidLink)
                    : IdentityValidationProblem(result);
            }

            // A successful reset also ends any lockout and signs out every device.
            await userManager.SetLockoutEndDateAsync(user, null);
            await userManager.ResetAccessFailedCountAsync(user);
            await tokenService.RevokeAllAsync(user.Id);
            return NoContent();
        }

        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("confirm-email")]
        public async Task<IActionResult> ConfirmEmail(ConfirmEmailDto dto)
        {
            const string invalidLink = "This confirmation link is invalid or has expired.";

            var user = await userManager.FindByIdAsync(dto.UserId);
            var token = AccountEmails.DecodeToken(dto.Token);
            if (user is null || token is null)
                return ProblemResult(StatusCodes.Status400BadRequest, invalidLink);

            if (user.EmailConfirmed)
                return NoContent();

            var result = await userManager.ConfirmEmailAsync(user, token);
            return result.Succeeded ? NoContent() : ProblemResult(StatusCodes.Status400BadRequest, invalidLink);
        }

        [Authorize]
        [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
        [HttpPost("resend-confirmation")]
        public async Task<IActionResult> ResendConfirmation()
        {
            var user = await userManager.GetUserAsync(User);
            if (user is null) return Unauthorized();

            if (user.EmailConfirmed)
                return ProblemResult(StatusCodes.Status400BadRequest, "Your email address is already confirmed.");

            await accountEmails.SendEmailConfirmationAsync(user);
            return NoContent();
        }

        private ActionResult IdentityValidationProblem(IdentityResult result)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Code, error.Description);
            return ValidationProblem();
        }

        private async Task<AppUser?> FindCurrentUserWithAddressAsync()
        {
            var userId = userManager.GetUserId(User);
            if (userId is null) return null;

            return await userManager.Users
                                    .Include(u => u.Address)
                                    .FirstOrDefaultAsync(u => u.Id == userId);
        }

        private async Task<UserDto> CreateUserDtoAsync(AppUser user)
            => await ToUserDtoAsync(user, await tokenService.IssueAsync(user));

        private async Task<UserDto> ToUserDtoAsync(AppUser user, AuthTokens tokens) => new()
        {
            Email = user.Email ?? string.Empty,
            DisplayName = user.DisplayName,
            EmailConfirmed = user.EmailConfirmed,
            Roles = (await userManager.GetRolesAsync(user)).ToList(),
            Token = tokens.AccessToken,
            TokenExpiresAt = tokens.AccessTokenExpiresAt,
            RefreshToken = tokens.RefreshToken,
            RefreshTokenExpiresAt = tokens.RefreshTokenExpiresAt,
        };
    }
}
