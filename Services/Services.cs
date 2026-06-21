using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudentManagementApi.Data;
using StudentManagementApi.Models;

namespace StudentManagementApi.Services;

// ===== JWT Settings =====
public class JwtSettings
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 480;
}

// ===== Auth Service (PIN-based) =====
public class AuthService
{
    private readonly AppDbContext _db;
    private readonly JwtSettings _jwtSettings;
    private const int MaxPinAttempts = 3;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public AuthService(AppDbContext db, JwtSettings jwtSettings)
    {
        _db = db;
        _jwtSettings = jwtSettings;
    }

    public async Task<User?> GetUserByUsername(string username)
    {
        return await _db.Users.FirstOrDefaultAsync(u => 
            u.Username.ToLower() == username.ToLower() && u.IsActive);
    }

    public bool VerifyPin(string? storedHash, string? providedPin)
    {
        if (string.IsNullOrEmpty(storedHash) || string.IsNullOrEmpty(providedPin))
            return false;
        return BCrypt.Net.BCrypt.Verify(providedPin, storedHash);
    }

    public string HashPin(string pin) => BCrypt.Net.BCrypt.HashPassword(pin);

    public async Task<string> SetPinAsync(User user, string newPin)
    {
        user.PinHash = HashPin(newPin);
        user.PinResetAttempts = 0;
        user.PinResetLockUntil = null;
        await _db.SaveChangesAsync();
        return user.PinHash;
    }

    public async Task RecordFailedAttempt(User user)
    {
        user.PinResetAttempts = (user.PinResetAttempts ?? 0) + 1;
        if (user.PinResetAttempts >= MaxPinAttempts)
        {
            user.PinResetLockUntil = DateTime.UtcNow.Add(LockoutDuration);
        }
        await _db.SaveChangesAsync();
    }

    public bool IsLockedOut(User user) => 
        user.PinResetLockUntil.HasValue && user.PinResetLockUntil > DateTime.UtcNow;

    public (string token, DateTime expiresAt) GenerateToken(User user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role),
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds
        );

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}

// ===== Permission Service =====
public class PermissionService
{
    private readonly AppDbContext _db;

    public PermissionService(AppDbContext db) => _db = db;

    public async Task<bool> HasPermissionAsync(int userId, string permissionCode)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return false;

        // Owner always has all permissions
        if (user.Role == "Owner") return true;

        return await _db.AdminPermissions
            .Where(ap => ap.AdminId == userId)
            .Include(ap => ap.Permission)
            .AnyAsync(ap => ap.Permission != null && ap.Permission.Code == permissionCode);
    }

    public async Task<List<string>> GetUserPermissionsAsync(int userId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user?.Role == "Owner") return new(); // Owner doesn't need explicit permissions

        return await _db.AdminPermissions
            .Where(ap => ap.AdminId == userId)
            .Include(ap => ap.Permission)
            .Select(ap => ap.Permission!.Code)
            .ToListAsync();
    }

    public async Task AssignPermissionsAsync(int adminId, List<string> permissionCodes)
    {
        var existingPermissions = await _db.AdminPermissions
            .Where(ap => ap.AdminId == adminId)
            .ToListAsync();
        _db.AdminPermissions.RemoveRange(existingPermissions);

        var permissionsToAdd = await _db.Permissions
            .Where(p => permissionCodes.Contains(p.Code))
            .ToListAsync();

        foreach (var permission in permissionsToAdd)
        {
            _db.AdminPermissions.Add(new AdminPermission { AdminId = adminId, PermissionId = permission.Id });
        }

        await _db.SaveChangesAsync();
    }
}

// ===== Attendance Service (Consecutive Absence Logic) =====
public class AttendanceService
{
    private readonly AppDbContext _db;
    private readonly AuditLogService _auditLog;

    public AttendanceService(AppDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    public async Task<bool> MarkAttendanceAsync(int sessionId, int studentId, bool isPresent, int userId)
    {
        var session = await _db.Sessions.FindAsync(sessionId);
        var student = await _db.Students.FindAsync(studentId);
        if (session == null || student == null) return false;

        // Check if locked (24 hours old)
        var sessionDate = DateTime.Parse(session.SessionDate).Date;
        var isLocked = (DateTime.UtcNow.Date - sessionDate).TotalDays >= 1;

        var existing = await _db.Attendances
            .FirstOrDefaultAsync(a => a.SessionId == sessionId && a.StudentId == studentId);

        if (existing != null && existing.IsLocked && !isPresent) 
        {
            // Can't modify locked attendance to absent (without Owner intervention)
            return false;
        }

        if (existing == null)
        {
            existing = new Attendance 
            { 
                SessionId = sessionId, 
                StudentId = studentId,
                Status = isPresent ? "Present" : "Absent",
                RecordedAt = DateTime.UtcNow,
                RecordedByUserId = userId,
                IsLocked = isLocked
            };
            _db.Attendances.Add(existing);
        }
        else
        {
            existing.Status = isPresent ? "Present" : "Absent";
            existing.RecordedAt = DateTime.UtcNow;
            existing.RecordedByUserId = userId;
            existing.IsLocked = isLocked;
        }

        await _db.SaveChangesAsync();

        // Update consecutive absence tracking
        if (!isPresent)
        {
            await UpdateConsecutiveAbsencesAsync(studentId, userId);
        }
        else
        {
            // Reset if present
            var tracking = await _db.ConsecutiveAbsenceTrackings.FirstOrDefaultAsync(cat => cat.StudentId == studentId);
            if (tracking != null)
            {
                tracking.ConsecutiveAbsenceCount = 0;
                tracking.HasWarning = false;
                tracking.LastAbsenceDate = null;
                await _db.SaveChangesAsync();
            }
        }

        return true;
    }

    private async Task UpdateConsecutiveAbsencesAsync(int studentId, int userId)
    {
        var student = await _db.Students.FindAsync(studentId);
        if (student == null) return;

        var tracking = await _db.ConsecutiveAbsenceTrackings
            .FirstOrDefaultAsync(cat => cat.StudentId == studentId);

        if (tracking == null)
        {
            tracking = new ConsecutiveAbsenceTracking { StudentId = studentId, ConsecutiveAbsenceCount = 1 };
            _db.ConsecutiveAbsenceTrackings.Add(tracking);
        }
        else
        {
            tracking.ConsecutiveAbsenceCount++;
        }

        tracking.LastAbsenceDate = DateTime.UtcNow.Date;

        // 2 consecutive absences = Warning
        if (tracking.ConsecutiveAbsenceCount >= 2)
        {
            tracking.HasWarning = true;
        }

        // 3 consecutive absences = Auto-expel
        if (tracking.ConsecutiveAbsenceCount >= 3)
        {
            student.Status = "Expelled";
            var expelled = new ExpelledStudent
            {
                StudentId = studentId,
                Reason = "Automatically expelled due to 3 consecutive absences.",
                Type = "Automatic",
                ExpelledAt = DateTime.UtcNow
            };
            _db.ExpelledStudents.Add(expelled);

            await _auditLog.LogActionAsync(userId, "student_expelled_automatic",
                $"Student {student.FullName} automatically expelled - 3 consecutive absences", studentId);
        }

        await _db.SaveChangesAsync();
    }

    public async Task<bool> IsAttendanceLocked(int attendanceId)
    {
        var attendance = await _db.Attendances.FindAsync(attendanceId);
        if (attendance == null) return true;
        
        var session = await _db.Sessions.FindAsync(attendance.SessionId);
        if (session == null) return true;

        var sessionDate = DateTime.Parse(session.SessionDate).Date;
        return (DateTime.UtcNow.Date - sessionDate).TotalDays >= 1;
    }

    public async Task<double> CalculateAttendancePercentageAsync(int studentId)
    {
        var total = await _db.Attendances.CountAsync(a => a.Student!.Id == studentId);
        if (total == 0) return 0;

        var present = await _db.Attendances.CountAsync(a => 
            a.Student!.Id == studentId && a.Status == "Present");

        return (double)present / total * 100;
    }
}

// ===== Audit Log Service =====
public class AuditLogService
{
    private readonly AppDbContext _db;

    public AuditLogService(AppDbContext db) => _db = db;

    public async Task LogActionAsync(int userId, string actionType, string details, 
        int? affectedStudentId = null, int? affectedGroupId = null, int? affectedAdminId = null)
    {
        var log = new AuditLog
        {
            UserId = userId,
            ActionType = actionType,
            Details = details,
            Timestamp = DateTime.UtcNow,
            AffectedStudentId = affectedStudentId,
            AffectedGroupId = affectedGroupId,
            AffectedAdminId = affectedAdminId
        };
        _db.AuditLogs.Add(log);
        await _db.SaveChangesAsync();
    }
}

// ===== Backup Service =====
public class BackupService
{
    private readonly AppDbContext _db;

    public BackupService(AppDbContext db) => _db = db;

    public async Task<string> CreateBackupAsync()
    {
        var data = new
        {
            users = await _db.Users.ToListAsync(),
            groups = await _db.Groups.ToListAsync(),
            students = await _db.Students.ToListAsync(),
            sessions = await _db.Sessions.ToListAsync(),
            attendances = await _db.Attendances.ToListAsync(),
            expelledStudents = await _db.ExpelledStudents.ToListAsync(),
            studentNotes = await _db.StudentNotes.ToListAsync(),
            auditLogs = await _db.AuditLogs.ToListAsync(),
        };

        return JsonSerializer.Serialize(data);
    }

    public async Task RestoreBackupAsync(string backupData)
    {
        // Implementation would deserialize and restore data
        // This is a placeholder - full implementation needed
        await Task.CompletedTask;
    }
}
