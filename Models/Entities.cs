using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StudentManagementApi.Models;

// ============ Users & Roles ============
public class User
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Username { get; set; } = string.Empty; // Case-insensitive unique

    public string? PinHash { get; set; } // Hashed PIN (null if not set yet)
    public int? PinResetAttempts { get; set; } = 0;
    public DateTime? PinResetLockUntil { get; set; }

    [MaxLength(200)]
    public string? FullName { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    public string? ProfilePictureUrl { get; set; }

    [Required, MaxLength(50)]
    public string Role { get; set; } = "Admin"; // Owner / Admin

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }

    public List<AdminPermission> Permissions { get; set; } = new();
    public List<StudentNote> StudentNotes { get; set; } = new();
    public List<AuditLog> AuditLogs { get; set; } = new();
}

// ============ Admin Permissions ============
public class Permission
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Code { get; set; } = string.Empty; // e.g., "create_students", "expel_students"

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }
}

public class AdminPermission
{
    public int AdminId { get; set; }
    public User? Admin { get; set; }

    public int PermissionId { get; set; }
    public Permission? Permission { get; set; }
}

// ============ Group ============
public class Group
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public List<GroupDay> Days { get; set; } = new();
    public List<Student> Students { get; set; } = new();
    public List<Session> Sessions { get; set; } = new();

    public bool IsArchived { get; set; } = false;
    public DateTime CreatedAt { get; set; }
}

public class GroupDay
{
    public int Id { get; set; }

    public int GroupId { get; set; }
    [ForeignKey(nameof(GroupId))]
    public Group? Group { get; set; }

    public int DayOfWeek { get; set; } // 0=Sunday ... 6=Saturday

    [Required, MaxLength(10)]
    public string StartTime { get; set; } = string.Empty; // "12:00"

    [Required, MaxLength(10)]
    public string EndTime { get; set; } = string.Empty; // "02:00"
}

// ============ Student ============
public class Student
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string ParentPhoneNumber { get; set; } = string.Empty;

    public int GroupId { get; set; }
    [ForeignKey(nameof(GroupId))]
    public Group? Group { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "Active"; // Active / Expelled

    public DateTime JoinDate { get; set; }

    public List<Attendance> AttendanceRecords { get; set; } = new();
    public List<StudentNote> Notes { get; set; } = new();
    public ExpelledStudent? ExpelledDetails { get; set; }
    public ConsecutiveAbsenceTracking? AbsenceTracking { get; set; }
}

// ============ Student Notes ============
public class StudentNote
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    [ForeignKey(nameof(StudentId))]
    public Student? Student { get; set; }

    [Required]
    public string Content { get; set; } = string.Empty;

    public int AuthorId { get; set; }
    [ForeignKey(nameof(AuthorId))]
    public User? Author { get; set; }

    public DateTime CreatedAt { get; set; }
}

// ============ Expelled Student ============
public class ExpelledStudent
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    [ForeignKey(nameof(StudentId))]
    public Student? Student { get; set; }

    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Type { get; set; } = "Manual"; // Automatic / Manual

    public DateTime ExpelledAt { get; set; }
}

// ============ Consecutive Absence Tracking ============
public class ConsecutiveAbsenceTracking
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    [ForeignKey(nameof(StudentId))]
    public Student? Student { get; set; }

    public int ConsecutiveAbsenceCount { get; set; } = 0;
    public DateTime? LastAbsenceDate { get; set; }
    public bool HasWarning { get; set; } = false; // 2 consecutive absences
}

// ============ Session ============
public class Session
{
    public int Id { get; set; }

    public int GroupId { get; set; }
    [ForeignKey(nameof(GroupId))]
    public Group? Group { get; set; }

    [Required, MaxLength(10)]
    public string SessionDate { get; set; } = string.Empty; // "2026-06-20"

    public List<Attendance> AttendanceRecords { get; set; } = new();
    public DateTime CreatedAt { get; set; }

    // Index on GroupId + SessionDate to prevent duplicates
}

// ============ Attendance ============
public class Attendance
{
    public int Id { get; set; }

    public int SessionId { get; set; }
    [ForeignKey(nameof(SessionId))]
    public Session? Session { get; set; }

    public int StudentId { get; set; }
    [ForeignKey(nameof(StudentId))]
    public Student? Student { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = string.Empty; // Present / Absent

    public DateTime RecordedAt { get; set; }
    public int? RecordedByUserId { get; set; }

    public bool IsLocked { get; set; } = false; // Locked after 24 hours
}

// ============ Audit Log ============
public class AuditLog
{
    public int Id { get; set; }

    public int UserId { get; set; }
    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }

    [Required, MaxLength(50)]
    public string ActionType { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Details { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Changes { get; set; } // JSON format: { "field": "old_value -> new_value" }

    public DateTime Timestamp { get; set; }

    public int? AffectedStudentId { get; set; }
    public int? AffectedGroupId { get; set; }
    public int? AffectedAdminId { get; set; }
}

// ============ Backup ============
public class Backup
{
    public int Id { get; set; }

    public int CreatedByUserId { get; set; }
    [ForeignKey(nameof(CreatedByUserId))]
    public User? CreatedBy { get; set; }

    public string BackupData { get; set; } = string.Empty; // JSON or serialized data

    public DateTime CreatedAt { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }
}

// ============ Settings ============
public class Setting
{
    [Key, MaxLength(100)]
    public string Key { get; set; } = string.Empty;
    
    public string Value { get; set; } = string.Empty;
}
