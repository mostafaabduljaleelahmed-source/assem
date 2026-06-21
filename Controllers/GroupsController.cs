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
[Route("api/groups")]
public class GroupsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PermissionService _permissionService;
    private readonly AuditLogService _auditLog;

    public GroupsController(AppDbContext db, PermissionService permissionService, AuditLogService auditLog)
    {
        _db = db;
        _permissionService = permissionService;
        _auditLog = auditLog;
    }

    private int GetUserId() => int.Parse(User.FindFirst("sub")?.Value ?? "0");

    private async Task<bool> CanCreateGroups() => 
        User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Owner" || 
        await _permissionService.HasPermissionAsync(GetUserId(), "create_groups");

    private GroupResponseDto ToDto(Group g) => new(
        g.Id, g.Name, 
        g.Days.Select(d => new GroupDayDto(d.DayOfWeek, d.StartTime, d.EndTime)).ToList(),
        0, 0, 0, 0, g.IsArchived);

    /// <summary>Get all groups</summary>
    [HttpGet]
    public async Task<ActionResult<List<GroupResponseDto>>> GetAll([FromQuery] bool includeArchived = false)
    {
        var query = _db.Groups.Include(g => g.Days).AsQueryable();
        if (!includeArchived) query = query.Where(g => !g.IsArchived);

        var groups = await query.OrderBy(g => g.Name).ToListAsync();
        return Ok(groups.Select(ToDto).ToList());
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<GroupResponseDto>> GetById(int id)
    {
        var group = await _db.Groups.Include(g => g.Days).FirstOrDefaultAsync(g => g.Id == id);
        if (group == null) return NotFound();
        return Ok(ToDto(group));
    }

    /// <summary>Create new group (requires create_groups permission)</summary>
    [HttpPost]
    public async Task<ActionResult<GroupResponseDto>> Create(GroupCreateDto dto)
    {
        if (!await CanCreateGroups())
            return Forbid();

        var group = new Group { Name = dto.Name };

        if (dto.Days != null)
        {
            foreach (var d in dto.Days)
            {
                group.Days.Add(new GroupDay
                {
                    DayOfWeek = d.DayOfWeek,
                    StartTime = d.StartTime,
                    EndTime = d.EndTime
                });
            }
        }

        group.CreatedAt = DateTime.UtcNow;
        _db.Groups.Add(group);
        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "group_created", $"Group '{group.Name}' created", affectedGroupId: group.Id);

        return CreatedAtAction(nameof(GetById), new { id = group.Id }, ToDto(group));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, GroupUpdateDto dto)
    {
        if (!await CanCreateGroups()) return Forbid();

        var group = await _db.Groups.FindAsync(id);
        if (group == null) return NotFound();

        group.Name = dto.Name;
        
        if (dto.Days != null)
        {
            _db.GroupDays.RemoveRange(group.Days);
            foreach (var d in dto.Days)
            {
                group.Days.Add(new GroupDay
                {
                    DayOfWeek = d.DayOfWeek,
                    StartTime = d.StartTime,
                    EndTime = d.EndTime
                });
            }
        }

        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "group_updated", $"Group '{group.Name}' updated", affectedGroupId: id);
        return NoContent();
    }

    /// <summary>Archive group (soft delete)</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await CanCreateGroups()) return Forbid();

        var group = await _db.Groups.FindAsync(id);
        if (group == null) return NotFound();

        group.IsArchived = true;
        await _db.SaveChangesAsync();
        await _auditLog.LogActionAsync(GetUserId(), "group_archived", $"Group '{group.Name}' archived", affectedGroupId: id);
        return NoContent();
    }

    /// <summary>Get students in group</summary>
    [HttpGet("{id}/students")]
    public async Task<ActionResult<List<StudentResponseDto>>> GetStudents(int id)
    {
        var students = await _db.Students
            .Where(s => s.GroupId == id && s.Status == "Active")
            .Include(s => s.AbsenceTracking)
            .OrderBy(s => s.FullName)
            .ToListAsync();

        return Ok(students.Select(s => new StudentResponseDto(
            s.Id, s.FullName, s.PhoneNumber, s.ParentPhoneNumber, s.GroupId, 
            s.Group?.Name ?? "", s.Status, s.JoinDate, 0, 0, 0, 0, 
            s.AbsenceTracking?.HasWarning ?? false, s.AbsenceTracking?.ConsecutiveAbsenceCount ?? 0)));
    }
}
