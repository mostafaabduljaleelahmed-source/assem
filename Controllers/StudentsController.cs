using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentManagementApi.Data;
using StudentManagementApi.DTOs;
using StudentManagementApi.Models;
using StudentManagementApi.Services;

namespace StudentManagementApi.Controllers;

[ApiController]
[Authorize]
[Route("api/students")]
public class StudentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PermissionService _permissionService;
    private readonly AuditLogService _auditLog;

    public StudentsController(AppDbContext db, PermissionService permissionService, AuditLogService auditLog)
    {
        _db = db;
        _permissionService = permissionService;
        _auditLog = auditLog;
    }

    private int GetUserId() => int.Parse(User.FindFirst("sub")?.Value ?? "0");
    private bool IsOwner() => User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Owner";

    private StudentResponseDto ToDto(Student s) => new(
        s.Id, s.FullName, s.PhoneNumber, s.ParentPhoneNumber, s.GroupId,
        s.Group?.Name ?? "", s.Status, s.JoinDate, 0, 0, 0, 0,
        s.AbsenceTracking?.HasWarning ?? false, s.AbsenceTracking?.ConsecutiveAbsenceCount ?? 0);

    [HttpGet]
    public async Task<ActionResult<List<StudentResponseDto>>> GetAll(
        [FromQuery] string? status, [FromQuery] string? search)
    {
        var query = _db.Students.Include(s => s.Group).Include(s => s.AbsenceTracking).AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(s => s.Status == status);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(s => 
                s.FullName.Contains(search) || 
                s.PhoneNumber.Contains(search) ||
                s.ParentPhoneNumber.Contains(search));

        var students = await query.OrderBy(s => s.FullName).ToListAsync();
        return Ok(students.Select(ToDto).ToList());
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<StudentResponseDto>> GetById(int id)
    {
        var student = await _db.Students.Include(s => s.Group).Include(s => s.AbsenceTracking)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (student == null) return NotFound();
        return Ok(ToDto(student));
    }

    [HttpPost]
    public async Task<ActionResult<StudentResponseDto>> Create(StudentCreateDto dto)
    {
        if (!IsOwner() && !await _permissionService.HasPermissionAsync(GetUserId(), "create_students"))
            return Forbid();

        var student = new Student
        {
            FullName = dto.FullName,
            PhoneNumber = dto.PhoneNumber,
            ParentPhoneNumber = dto.ParentPhoneNumber,
            GroupId = dto.GroupId,
            Status = "Active",
            JoinDate = DateTime.UtcNow,
            AbsenceTracking = new ConsecutiveAbsenceTracking { ConsecutiveAbsenceCount = 0, HasWarning = false }
        };

        _db.Students.Add(student);
        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "student_created", $"Student '{student.FullName}' created", affectedStudentId: student.Id);

        return CreatedAtAction(nameof(GetById), new { id = student.Id }, ToDto(student));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, StudentUpdateDto dto)
    {
        if (!IsOwner() && !await _permissionService.HasPermissionAsync(GetUserId(), "edit_students"))
            return Forbid();

        var student = await _db.Students.FindAsync(id);
        if (student == null) return NotFound();

        student.FullName = dto.FullName;
        student.PhoneNumber = dto.PhoneNumber;
        student.ParentPhoneNumber = dto.ParentPhoneNumber;
        student.GroupId = dto.GroupId ?? student.GroupId;

        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "student_updated", $"Student '{student.FullName}' updated", affectedStudentId: id);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!IsOwner() && !await _permissionService.HasPermissionAsync(GetUserId(), "delete_students"))
            return Forbid();

        var student = await _db.Students.FindAsync(id);
        if (student == null) return NotFound();

        _db.Students.Remove(student);
        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "student_deleted", $"Student '{student.FullName}' deleted", affectedStudentId: id);
        return NoContent();
    }

    /// <summary>Manually expel student (requires expel_students)</summary>
    [HttpPost("{id}/expel")]
    public async Task<IActionResult> ManualExpel(int id, ManualExpelDto dto)
    {
        if (!IsOwner() && !await _permissionService.HasPermissionAsync(GetUserId(), "expel_students"))
            return Forbid();

        var student = await _db.Students.FindAsync(id);
        if (student == null) return NotFound();

        student.Status = "Expelled";
        var expelled = new ExpelledStudent
        {
            StudentId = id,
            Reason = dto.Reason,
            Type = "Manual",
            ExpelledAt = DateTime.UtcNow
        };

        _db.ExpelledStudents.Add(expelled);
        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "student_expelled_manual", 
            $"Student '{student.FullName}' manually expelled. Reason: {dto.Reason}", affectedStudentId: id);

        return NoContent();
    }

    /// <summary>Restore expelled student</summary>
    [HttpPost("{id}/restore")]
    public async Task<IActionResult> Restore(int id)
    {
        if (!IsOwner() && !await _permissionService.HasPermissionAsync(GetUserId(), "restore_students"))
            return Forbid();

        var student = await _db.Students.FindAsync(id);
        if (student == null) return NotFound();

        student.Status = "Active";
        var expelled = await _db.ExpelledStudents.FirstOrDefaultAsync(e => e.StudentId == id);
        if (expelled != null) _db.ExpelledStudents.Remove(expelled);

        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "student_restored", 
            $"Student '{student.FullName}' restored", affectedStudentId: id);

        return NoContent();
    }

    /// <summary>Get attendance history for student</summary>
    [HttpGet("{id}/attendance-history")]
    public async Task<ActionResult<StudentAttendanceHistoryDto>> GetAttendanceHistory(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student == null) return NotFound();

        var records = await _db.Attendances
            .Where(a => a.StudentId == id)
            .Include(a => a.Session)
            .OrderByDescending(a => a.RecordedAt)
            .ToListAsync();

        int total = records.Count;
        int present = records.Count(r => r.Status == "Present");
        int absent = records.Count(r => r.Status == "Absent");
        double percentage = total == 0 ? 0 : (double)present / total * 100;

        return Ok(new StudentAttendanceHistoryDto(
            id, student.FullName, total, present, absent, percentage,
            records.Select(r => new AttendanceHistoryItemDto(
                r.Session?.SessionDate ?? "", r.Status, r.RecordedAt)).ToList()));
    }

    /// <summary>Add note to student</summary>
    [HttpPost("{id}/notes")]
    public async Task<IActionResult> AddNote(int id, StudentNoteCreateDto dto)
    {
        var student = await _db.Students.FindAsync(id);
        if (student == null) return NotFound();

        var note = new StudentNote
        {
            StudentId = id,
            Content = dto.Content,
            AuthorId = GetUserId(),
            CreatedAt = DateTime.UtcNow
        };

        _db.StudentNotes.Add(note);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Get all notes for student</summary>
    [HttpGet("{id}/notes")]
    public async Task<ActionResult<List<StudentNoteResponseDto>>> GetNotes(int id)
    {
        var notes = await _db.StudentNotes
            .Where(n => n.StudentId == id)
            .Include(n => n.Author)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

        return Ok(notes.Select(n => new StudentNoteResponseDto(
            n.Id, n.Content, n.Author?.FullName ?? n.Author?.Username ?? "", n.CreatedAt)).ToList());
    }
}
