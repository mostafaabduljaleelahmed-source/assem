using Microsoft.EntityFrameworkCore;
using StudentManagementApi.Models;

namespace StudentManagementApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<AdminPermission> AdminPermissions => Set<AdminPermission>();

    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupDay> GroupDays => Set<GroupDay>();

    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentNote> StudentNotes => Set<StudentNote>();
    public DbSet<ExpelledStudent> ExpelledStudents => Set<ExpelledStudent>();
    public DbSet<ConsecutiveAbsenceTracking> ConsecutiveAbsenceTrackings => Set<ConsecutiveAbsenceTracking>();

    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Attendance> Attendances => Set<Attendance>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Backup> Backups => Set<Backup>();
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ===== Unique Constraints =====
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique()
            .HasDatabaseName("IX_User_Username_Unique");

        modelBuilder.Entity<Session>()
            .HasIndex(s => new { s.GroupId, s.SessionDate })
            .IsUnique()
            .HasDatabaseName("IX_Session_GroupId_SessionDate_Unique");

        modelBuilder.Entity<Attendance>()
            .HasIndex(a => new { a.SessionId, a.StudentId })
            .IsUnique()
            .HasDatabaseName("IX_Attendance_SessionId_StudentId_Unique");

        modelBuilder.Entity<ExpelledStudent>()
            .HasOne(es => es.Student)
            .WithOne(s => s.ExpelledDetails)
            .HasForeignKey<ExpelledStudent>(es => es.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ConsecutiveAbsenceTracking>()
            .HasOne(cat => cat.Student)
            .WithOne(s => s.AbsenceTracking)
            .HasForeignKey<ConsecutiveAbsenceTracking>(cat => cat.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AdminPermission>()
            .HasKey(ap => new { ap.AdminId, ap.PermissionId });

        modelBuilder.Entity<AdminPermission>()
            .HasOne(ap => ap.Admin)
            .WithMany(u => u.Permissions)
            .HasForeignKey(ap => ap.AdminId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AdminPermission>()
            .HasOne(ap => ap.Permission)
            .WithMany()
            .HasForeignKey(ap => ap.PermissionId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Student>()
            .HasOne(s => s.Group)
            .WithMany(g => g.Students)
            .HasForeignKey(s => s.GroupId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<GroupDay>()
            .HasOne(gd => gd.Group)
            .WithMany(g => g.Days)
            .HasForeignKey(gd => gd.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Session>()
            .HasOne(s => s.Group)
            .WithMany(g => g.Sessions)
            .HasForeignKey(s => s.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        // Soft delete for groups - must be after relationships
        modelBuilder.Entity<Group>()
            .HasQueryFilter(g => !g.IsArchived);

        modelBuilder.Entity<StudentNote>()
            .HasOne(sn => sn.Student)
            .WithMany(s => s.Notes)
            .HasForeignKey(sn => sn.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<StudentNote>()
            .HasOne(sn => sn.Author)
            .WithMany(u => u.StudentNotes)
            .HasForeignKey(sn => sn.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        base.OnModelCreating(modelBuilder);
    }
}
