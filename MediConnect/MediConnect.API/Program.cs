using MediConnect.API.Data;
using MediConnect.API.Models.Authentication;
using MediConnect.API.Repositories.Authentication;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Services.Authentication;
using MediConnect.API.Services.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 262_144_000; // 260 MB (supports up to 250 MB uploads + multipart overhead)
});
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 262_144_000; // 260 MB
});

// ==========================================
// 1. Add Services to the Container
// ==========================================
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter 'Bearer {your JWT token}'"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ==========================================
// 2. Database Connection Registration
// ==========================================
builder.Services.AddSingleton<DbConnectionFactory>();

// ==========================================
// 3. Password Hashing Registration
// ==========================================
builder.Services.AddSingleton<PasswordHasher<AppUser>>();
builder.Services.AddSingleton<PasswordHashingService>();

// ==========================================
// 4. Registration Services
// ==========================================
builder.Services.AddScoped<RegistrationRepository>();
builder.Services.AddScoped<RegistrationService>();

// ==========================================
// 5. Login Services
// ==========================================
var loginLockoutOptions = new LoginLockoutOptions();
builder.Configuration.GetSection("LoginLockout").Bind(loginLockoutOptions);
builder.Services.AddSingleton(loginLockoutOptions);
builder.Services.AddScoped<LoginRepository>();
builder.Services.AddScoped<LoginService>();

// ==========================================
// 5b. Password Reset & Email Services
// ==========================================
var passwordResetOptions = new PasswordResetOptions();
builder.Configuration.GetSection("PasswordReset").Bind(passwordResetOptions);

if (passwordResetOptions.OtpExpiryMinutes <= 0
    || passwordResetOptions.ResetAuthorizationExpiryMinutes <= 0
    || passwordResetOptions.MaxOtpAttempts <= 0
    || passwordResetOptions.RequestCooldownSeconds < 0
    || passwordResetOptions.MaxRequestsPerEmailPerHour <= 0)
{
    throw new InvalidOperationException("PasswordReset settings are invalid.");
}

var emailSettings = new EmailSettings();
builder.Configuration.GetSection("EmailSettings").Bind(emailSettings);

builder.Services.AddSingleton(passwordResetOptions);
builder.Services.AddSingleton(emailSettings);
builder.Services.AddScoped<PasswordResetRepository>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<PasswordResetService>();

// ==========================================
// 6. Role & Permission Services
// ==========================================
builder.Services.AddScoped<RoleRepository>();
builder.Services.AddScoped<PermissionRepository>();
builder.Services.AddScoped<RolePermissionRepository>();
builder.Services.AddScoped<UserRoleRepository>();
builder.Services.AddScoped<AuthorizationRepository>();
builder.Services.AddScoped<RoleService>();
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<RolePermissionService>();
builder.Services.AddScoped<UserRoleService>();
builder.Services.AddScoped<PermissionAuthorizationService>();

// ==========================================
// 7. Menu Services
// ==========================================
builder.Services.AddScoped<MenuRepository>();
builder.Services.AddScoped<RoleMenuPermissionRepository>();
builder.Services.AddScoped<UserMenuPermissionRepository>();
builder.Services.AddScoped<MenuService>();
builder.Services.AddScoped<RoleMenuPermissionService>();
builder.Services.AddScoped<MenuAuthorizationService>();

// ==========================================
// 8. Doctor Services
// ==========================================
builder.Services.AddScoped<MediConnect.API.Repositories.Doctor.DoctorProfileRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Doctor.DoctorProfileService>();
builder.Services.AddScoped<MediConnect.API.Repositories.Doctor.PublicDoctorRepository>();

// ==========================================
// 9. Patient Services
// ==========================================
builder.Services.AddScoped<MediConnect.API.Repositories.Patient.PatientRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Patient.PatientService>();

// ==========================================
// 10. Appointment Services
// ==========================================
builder.Services.AddScoped<MediConnect.API.Repositories.Appointment.AppointmentRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Appointment.AppointmentService>();
builder.Services.AddScoped<MediConnect.API.Repositories.Appointment.AppointmentRequestRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Appointment.AppointmentRequestService>();

// ==========================================
// 10. Prescription Services
// ==========================================
builder.Services.AddScoped<MediConnect.API.Repositories.Prescription.PrescriptionRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Prescription.PrescriptionService>();

// ==========================================
// 10b. Public website inquiries (contact/appointment request)
// ==========================================
builder.Services.AddScoped<MediConnect.API.Repositories.Public.PublicInquiryRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Public.PublicInquiryService>();
builder.Services.AddScoped<MediConnect.API.Repositories.Contact.ContactMessageRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Contact.ContactMessageService>();

// ==========================================
// 11. Doctor Content Services
// ==========================================
builder.Services.AddScoped<MediConnect.API.Repositories.Content.DoctorContentRepository>();
builder.Services.AddScoped<MediConnect.API.Repositories.Content.ContentAccessRepository>();
builder.Services.AddScoped<MediConnect.API.Repositories.Content.WebsiteSettingRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Content.WebsiteSettingService>();
builder.Services.AddScoped<MediConnect.API.Repositories.NoticeBoard.NoticeBoardRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Content.FileMagicValidator>();
builder.Services.AddScoped<MediConnect.API.Repositories.Blog.BlogRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Blog.BlogService>();
builder.Services.AddScoped<MediConnect.API.Services.Content.DoctorContentService>();

// ==========================================
// 12. Admin Dashboard
// ==========================================
builder.Services.AddScoped<MediConnect.API.Repositories.Dashboard.DashboardRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Dashboard.DashboardService>();
builder.Services.AddScoped<MediConnect.API.Repositories.NotificationRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Notifications.NotificationService>();
builder.Services.AddScoped<MediConnect.API.Repositories.DetailedReportsRepository>();
builder.Services.AddScoped<MediConnect.API.Services.Reports.DetailedReportsService>();

// ==========================================
// 7. Refresh Token Services
// ==========================================
var refreshTokenOptions = new RefreshTokenOptions();
builder.Configuration.GetSection("RefreshToken").Bind(refreshTokenOptions);

if (refreshTokenOptions.ExpirationDays <= 0)
{
    throw new InvalidOperationException("RefreshToken:ExpirationDays must be a positive integer.");
}

builder.Services.AddSingleton(refreshTokenOptions);
builder.Services.AddScoped<RefreshTokenRepository>();
builder.Services.AddScoped<RefreshTokenService>();

// ==========================================
// 6. JWT Authentication
// ==========================================
var jwtSecretKey = builder.Configuration["JwtSettings:SecretKey"];
var jwtIssuer = builder.Configuration["JwtSettings:Issuer"];
var jwtAudience = builder.Configuration["JwtSettings:Audience"];
var jwtExpirationMinutesText = builder.Configuration["JwtSettings:AccessTokenExpirationMinutes"];

if (string.IsNullOrWhiteSpace(jwtSecretKey)
    || string.IsNullOrWhiteSpace(jwtIssuer)
    || string.IsNullOrWhiteSpace(jwtAudience)
    || string.IsNullOrWhiteSpace(jwtExpirationMinutesText))
{
    throw new InvalidOperationException("JWT settings are not fully configured.");
}

if (Encoding.UTF8.GetByteCount(jwtSecretKey) < 32)
{
    throw new InvalidOperationException("JWT secret key must be at least 32 bytes long.");
}

if (!int.TryParse(jwtExpirationMinutesText, out var jwtExpirationMinutes)
    || jwtExpirationMinutes <= 0)
{
    throw new InvalidOperationException("JwtSettings:AccessTokenExpirationMinutes must be a positive integer.");
}

builder.Services.AddSingleton(new JwtTokenService(builder.Configuration));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecretKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// ==========================================
// 6b. Password reset rate limiting (per client IP)
// ==========================================
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("ForgotPassword", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("VerifyPasswordResetOtp", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("ResetPassword", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            success = false,
            message = "Too many password reset requests. Please try again later."
        }, cancellationToken);
    };
});

// ==========================================
// 5. CORS Configuration
// ==========================================
builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
    options.AddPolicy("AllowUI", policy =>
    {
        if (allowedOrigins.Length > 0)
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Microsoft.AspNetCore.Http.BadHttpRequestException ex) when (
        ex.StatusCode == StatusCodes.Status413PayloadTooLarge ||
        ex.StatusCode == StatusCodes.Status400BadRequest)
    {
        if (!context.Response.HasStarted)
        {
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { message = "The selected file is too large. Video size cannot exceed 250 MB." });
        }
    }
});

// Keep database/provider exception details out of API responses in every environment.
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    context.Response.ContentType = "application/json";
    await context.Response.WriteAsJsonAsync(new { message = "An unexpected server error occurred." });
}));

// ==========================================
// 4. Configure HTTP Request Pipeline
// ==========================================
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowUI");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
