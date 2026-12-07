using MediConnect.API.Services.Authentication;
using MediConnect.API.ViewModels.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediConnect.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthenticationController : ControllerBase
{
    private readonly RegistrationService _registrationService;
    private readonly LoginService _loginService;
    private readonly RefreshTokenService _refreshTokenService;

    public AuthenticationController(
        RegistrationService registrationService,
        LoginService loginService,
        RefreshTokenService refreshTokenService)
    {
        _registrationService = registrationService;
        _loginService = loginService;
        _refreshTokenService = refreshTokenService;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequestVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new AuthResponseVM
            {
                Success = false,
                Message = "Validation failed.",
                Data = ModelState
            });
        }

        try
        {
            var result = await _registrationService.RegisterAsync(request);

            if (result.Success)
            {
                return StatusCode(StatusCodes.Status201Created, new AuthResponseVM
                {
                    Success = true,
                    Message = result.Message,
                    Data = new
                    {
                        userId = result.UserId
                    }
                });
            }

            if (result.IsDuplicate)
            {
                return Conflict(new AuthResponseVM
                {
                    Success = false,
                    Message = result.Message
                });
            }

            return StatusCode(StatusCodes.Status500InternalServerError, new AuthResponseVM
            {
                Success = false,
                Message = result.Message
            });
        }
        catch
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthResponseVM
            {
                Success = false,
                Message = "An unexpected error occurred."
            });
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequestVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new AuthResponseVM
            {
                Success = false,
                Message = "Validation failed.",
                Data = ModelState
            });
        }

        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();

        try
        {
            var result = await _loginService.LoginAsync(request, ipAddress, userAgent);

            if (result.Success)
            {
                return StatusCode(result.StatusCode, new AuthResponseVM
                {
                    Success = true,
                    Message = result.Message,
                    Data = result.Response
                });
            }

            return StatusCode(result.StatusCode, new AuthResponseVM
            {
                Success = false,
                Message = result.Message
            });
        }
        catch
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthResponseVM
            {
                Success = false,
                Message = "An unexpected error occurred."
            });
        }
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var userName = User.FindFirstValue(ClaimTypes.Name);
        var email = User.FindFirstValue(ClaimTypes.Email);
        var roles = User.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToList();

        return Ok(new
        {
            userId,
            userName,
            email,
            roles
        });
    }

    [Authorize(Roles = "Super Admin")]
    [HttpGet("admin-test")]
    public IActionResult AdminTest()
    {
        return Ok(new
        {
            message = "Super Admin access granted."
        });
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequestVM request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new AuthResponseVM
            {
                Success = false,
                Message = "Validation failed.",
                Data = ModelState
            });
        }

        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();

        try
        {
            var result = await _refreshTokenService.RefreshAsync(request.RefreshToken, ipAddress);

            if (result.Success)
            {
                return Ok(new AuthResponseVM
                {
                    Success = true,
                    Message = result.Message,
                    Data = result.Response
                });
            }

            return StatusCode(result.StatusCode, new AuthResponseVM
            {
                Success = false,
                Message = result.Message
            });
        }
        catch
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthResponseVM
            {
                Success = false,
                Message = "An unexpected error occurred."
            });
        }
    }
}