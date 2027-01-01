using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IPasswordTransportCryptoService _crypto;
    private readonly IZohoOtpService _otp;

    public AuthController(
        IAuthService auth,
        IPasswordTransportCryptoService crypto,
        IZohoOtpService otp)
    {
        _auth = auth;
        _crypto = crypto;
        _otp = otp;
    }

    [HttpGet("public-key")]
    [AllowAnonymous]
    public ActionResult<PublicKeyResponse> GetPublicKey()
        => Ok(new PublicKeyResponse("RSA-OAEP-256", _crypto.GetPublicKeySpkiBase64()));

    [HttpPost("send-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> SendOtp([FromBody] SendOtpRequest request, CancellationToken ct)
    {
        var (expiresAtUtc, devPreviewOtp) = await _otp.SendOtpAsync(request.Email, request.Name, ct);
        return Ok(new { expiresAtUtc, devPreviewOtp });
    }

    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request, CancellationToken ct)
    {
        var verified = await _otp.VerifyOtpAsync(request.Email, request.OtpCode, false, ct);
        return Ok(new { verified });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _auth.LoginAsync(request, ip, ct));
    }

    [HttpPost("login-otp/send")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> SendLoginOtp([FromBody] SendOtpRequest request, CancellationToken ct)
    {
        var (expiresAtUtc, devPreviewOtp) = await _auth.SendLoginOtpAsync(request.Email, ct);
        return Ok(new { expiresAtUtc, devPreviewOtp });
    }

    [HttpPost("login-otp/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> LoginWithOtp([FromBody] LoginWithOtpRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _auth.LoginWithOtpAsync(request, ip, ct));
    }

    [HttpPost("forgot-password/send-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> SendForgotPasswordOtp([FromBody] SendOtpRequest request, CancellationToken ct)
    {
        var (expiresAtUtc, devPreviewOtp) = await _auth.SendForgotPasswordOtpAsync(request.Email, ct);
        return Ok(new { expiresAtUtc, devPreviewOtp });
    }

    [HttpPost("forgot-password/reset")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPasswordWithOtp([FromBody] ResetPasswordWithOtpRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _auth.ResetPasswordWithOtpAsync(request, ip, ct);
        return Ok(new { reset = true });
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> RegisterTeacher([FromBody] RegisterTeacherRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _auth.RegisterTeacherAsync(request, ip, ct));
    }

    [HttpPost("register-student")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> RegisterStudent([FromBody] RegisterStudentRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _auth.RegisterStudentAsync(request, ip, ct));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _auth.RefreshAsync(request, ip, ct));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        await _auth.RevokeRefreshTokenAsync(request.RefreshToken, ct);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> GetMe(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _auth.GetProfileAsync(userId, ct));
    }

    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> UpdateMe([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _auth.UpdateProfileAsync(userId, request, ct));
    }
}
