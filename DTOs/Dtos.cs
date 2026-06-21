namespace StudentManagementApi.DTOs;

// ===== Auth =====
public record LoginDto(string Username, string? Pin = null);
public record AuthResponseDto(string Token, string Username, string Role, DateTime ExpiresAt);
public record SetPinDto(string NewPin, string ConfirmPin);

// ===== User/Admin =====
public record AdminCreateDto(string Username, string? FullName, string? PhoneNumber);
public record AdminUpdateDto(string Username, string? FullName, string? PhoneNumber);
public record AdminResponseDto(int Id, string Username, string? FullName, string? PhoneNumber, bool IsActive, List<string> PermissionCodes);
public record AdminPermissionDto(List<string> PermissionCodes); // Codes to assign
public record ResetAdminPinDto(int AdminId);

// ===== Group =====
public record GroupDayDto(int DayOfWeek, string StartTime, string EndTime); // 0=Sunday, 6=Saturday
public record GroupCreateDto(string Name, List<GroupDayDto> Days);
public record GroupUpdateDto(string Name, List<GroupDayDto>? Days);
public record GroupResponseDto(int Id, string Name, List<GroupDayDto> Days, int TotalStudents, int TotalSessions, double AttendanceRate, int ExpelledCount, bool IsArchived);

// ===== Student =====
public record StudentCreateDto(string FullName, string PhoneNumber, string ParentPhoneNumber, int GroupId);
public record StudentUpdateDto(string FullName, string PhoneNumber, string ParentPhoneNumber, int? GroupId);
public record StudentTransferDto(int TargetGroupId);
public record StudentResponseDto(
    int Id,
    string FullName,
    string PhoneNumber,
    string ParentPhoneNumber,
    int GroupId,
    string GroupName,
    string Status,
    DateTime JoinDate,
    double AttendancePercentage,
    int TotalSessions,
    int PresentCount,
    int AbsentCount,
    bool HasConsecutiveAbsenceWarning,
    int ConsecutiveAbsenceCount
);

// ===== Student Notes =====
public record StudentNoteCreateDto(string Content);
public record StudentNoteResponseDto(int Id, string Content, string AuthorName, DateTime CreatedAt);

// ===== Expulsion =====
public record ManualExpelDto(string Reason);
public record RestoreStudentDto(string RestorationReason);
public record ExpelledStudentResponseDto(int Id, int StudentId, string StudentName, string GroupName, DateTime ExpelledAt, string ExpulsionType, string Reason);

// ===== Session =====
public record SessionCreateDto(int GroupId, string SessionDate); // "2026-06-20"
public record SessionResponseDto(int Id, int GroupId, string GroupName, string SessionDate);
public record AttendanceQuickMarkDto(int StudentId, bool IsPresent);

// ===== Attendance =====
public record AttendanceResponseDto(
    int Id,
    int StudentId,
    string StudentName,
    int SessionId,
    string Status,
    DateTime RecordedAt,
    bool IsLocked
);
public record AttendanceHistoryItemDto(
    string SessionDate,
    string Status,
    DateTime RecordedAt
);
public record StudentAttendanceHistoryDto(
    int StudentId,
    string StudentName,
    int TotalSessions,
    int PresentSessions,
    int AbsentSessions,
    double AttendancePercentage,
    List<AttendanceHistoryItemDto> History
);

// ===== Audit Log =====
public record AuditLogResponseDto(
    int Id,
    string UserUsername,
    string UserRole,
    string ActionType,
    string Details,
    DateTime Timestamp,
    int? AffectedStudentId,
    int? AffectedGroupId,
    int? AffectedAdminId
);

// ===== Dashboard =====
public record DashboardStatsDto(
    int TotalStudents,
    int ActiveStudents,
    int ExpelledStudents,
    int SessionsToday,
    int AbsencesToday,
    int StudentsWithWarnings,
    List<RecentStudentDto> RecentStudents
);
public record RecentStudentDto(int Id, string FullName, string GroupName, DateTime JoinDate);

// ===== Backup =====
public record BackupCreateDto(string? Description);
public record BackupResponseDto(int Id, DateTime CreatedAt, string? Description);

// ===== Permission =====
public record PermissionResponseDto(string Code, string Name, string? Description);
