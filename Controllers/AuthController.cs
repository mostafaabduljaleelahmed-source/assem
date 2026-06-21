using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentManagementApi.Data;
using StudentManagementApi.DTOs;
using StudentManagementApi.Services;

namespace StudentManagementApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AuthService _authService;
    private readonly AuditLogService _auditLog;

    public AuthController(AppDbContext db, AuthService authService, AuditLogService auditLog)
    {
        _db = db;
        _authService = authService;
        _auditLog = auditLog;
    }

    /// <summary>Login with Username and PIN. First login without PIN returns 403 with message to set PIN.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Login(LoginDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Username))
            return BadRequest("Username is required");

        var user = await _authService.GetUserByUsername(dto.Username);
        if (user == null)
            return Unauthorized("Invalid username or PIN");

        // Check if locked out
        if (_authService.IsLockedOut(user))
            return StatusCode(429, "Account locked. Try again later.");

        // First login (no PIN set)
        if (string.IsNullOrEmpty(user.PinHash))
        {
            return StatusCode(403, new { message = "PIN not set. Please set your PIN first.", requiresSetPin = true });
        }

        // Verify PIN
        if (string.IsNullOrEmpty(dto.Pin) || !_authService.VerifyPin(user.PinHash, dto.Pin))
        {
            await _authService.RecordFailedAttempt(user);
            return Unauthorized("Invalid username or PIN");
        }

        // Reset failed attempts
        user.PinResetAttempts = 0;
        user.PinResetLockUntil = null;
        await _db.SaveChangesAsync();

        var (token, expires) = _authService.GenerateToken(user);
        await _auditLog.LogActionAsync(user.Id, "login", $"User {user.Username} logged in");

        return Ok(new AuthResponseDto(token, user.Username, user.Role, expires));
    }

    /// <summary>Set PIN for first-time login.</summary>
    [HttpPost("set-pin")]
    [AllowAnonymous]
    public async Task<IActionResult> SetPin([FromBody] LoginDto dto, [FromQuery] SetPinDto pinDto)
    {
        if (string.IsNullOrWhiteSpace(dto.Username))
            return BadRequest("Username is required");

        if (pinDto.NewPin != pinDto.ConfirmPin)
            return BadRequest("PINs do not match");

        if (string.IsNullOrWhiteSpace(pinDto.NewPin) || pinDto.NewPin.Length < 4)
            return BadRequest("PIN must be at least 4 characters");

        var user = await _authService.GetUserByUsername(dto.Username);
        if (user == null)
            return NotFound("User not found");

        if (!string.IsNullOrEmpty(user.PinHash))
            return BadRequest("PIN already set");

        await _authService.SetPinAsync(user, pinDto.NewPin);
        await _auditLog.LogActionAsync(user.Id, "pin_set", $"User {user.Username} set PIN");

        return Ok(new { message = "PIN set successfully. Login with your username and PIN." });
    }

    /// <summary>Change own PIN (authenticated users only).</summary>
    [HttpPost("change-pin")]
    [Authorize]
    public async Task<IActionResult> ChangePin([FromBody] SetPinDto dto)
    {
        if (dto.NewPin != dto.ConfirmPin)
            return BadRequest("PINs do not match");

        var userId = int.Parse(User.FindFirst("sub")?.Value ?? "0");
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return NotFound();

        await _authService.SetPinAsync(user, dto.NewPin);
        await _auditLog.LogActionAsync(userId, "pin_changed", $"User {user.Username} changed PIN");

        return Ok(new { message = "PIN changed successfully" });
    }
}
