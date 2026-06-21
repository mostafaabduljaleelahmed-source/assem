using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using StudentManagementApi.Data;
using StudentManagementApi.Services;
using StudentManagementApi.Models;

var builder = WebApplication.CreateBuilder(args);

// DbContext
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// JWT Settings
var jwtSettings = new JwtSettings();
builder.Configuration.GetSection("Jwt").Bind(jwtSettings);
builder.Services.AddSingleton(jwtSettings);

// Services
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddScoped<BackupService>();

// Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key))
        };
    });

builder.Services.AddAuthorization();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
    });
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Student Management API",
        Version = "v1",
        Description = "Complete Student Management System with Role-Based Access Control"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter: Bearer {token}"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Auto-migrate and seed default data
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    // Create default Owner account
    if (!db.Users.Any(u => u.Username.ToLower() == "assem"))
    {
        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        var owner = new User
        {
            Username = "Assem",
            Role = "Owner",
            FullName = "System Owner",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            PinHash = authService.HashPin("1234") // PIN: 1234
        };
        db.Users.Add(owner);
        db.SaveChanges();
    }

    // Create default permissions
    var permissionCodes = new[]
    {
        ("create_students", "Create Students"),
        ("edit_students", "Edit Students"),
        ("delete_students", "Delete Students"),
        ("create_groups", "Create Groups"),
        ("edit_groups", "Edit Groups"),
        ("delete_groups", "Delete Groups"),
        ("create_sessions", "Create Sessions"),
        ("edit_attendance", "Edit Attendance"),
        ("expel_students", "Expel Students"),
        ("restore_students", "Restore Students"),
        ("view_reports", "View Reports"),
        ("manage_other_admins", "Manage Other Admins")
    };

    foreach (var (code, name) in permissionCodes)
    {
        if (!db.Permissions.Any(p => p.Code == code))
        {
            db.Permissions.Add(new Permission { Code = code, Name = name });
        }
    }
    db.SaveChanges();
}

app.UseSwagger();
app.UseSwaggerUI();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
