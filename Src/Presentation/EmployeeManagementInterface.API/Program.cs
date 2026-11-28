
using EmployeeManagement.Application.Dto.EmployeeDtos;
using EmployeeManagement.Application.Exceptions.CustomExceptionMiddleware;
using EmployeeManagement.Application.Extensions;
using EmployeeManagement.Application.Queries.GetEmployeeByID;
using EmployeeManagement.Application.Services;
using EmployeeManagement.Domain.Entities;
using EmployeeManagement.Domain.Interfaces;
using EmployeeManagement.Infrastructure.Extension;
using EmployeeManagement.Infrastructure.Persistence;

using FluentValidation;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using NLog.Web;

using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// --------------------------------------------------
// 1. Fluent Validation
// --------------------------------------------------

builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

builder.Services.AddValidatorsFromAssemblyContaining<EmployeeDtoValidator>();

builder.Services.AddScoped<IValidator<EmployeeDto>, EmployeeDtoValidator>();

// --------------------------------------------------
// 2. MediatR
// --------------------------------------------------

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(
        typeof(GetEmployeeByEmailIdQuery).Assembly);
});

// --------------------------------------------------
// 3. Controllers
// --------------------------------------------------

builder.Services.AddControllers();

// --------------------------------------------------
// 4. SQL Server Database Configuration
// --------------------------------------------------

string constr = builder.Configuration.GetConnectionString("DbConnection")
    ?? throw new InvalidOperationException(
        "DbConnection is missing from configuration.");

builder.Services.AddDbContext<EmployeeManagementContext>(options =>
{
    options.UseSqlServer(constr, sqloptions =>
    {
        sqloptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null);
    });
}, ServiceLifetime.Scoped);

// --------------------------------------------------
// 5. NLog Configuration
// --------------------------------------------------

builder.Host.UseNLog();

builder.Services.AddLogging(loggingbuilders =>
{
    loggingbuilders.ClearProviders();
    loggingbuilders.AddNLogWeb();
});

// --------------------------------------------------
// 6. Dependency Injection
// --------------------------------------------------

builder.Services.EmployeeManagementDependencies();

builder.Services.AddInfaDependencies(constr);

// --------------------------------------------------
// 7. JWT Configuration
// --------------------------------------------------

var jwtSettings = builder.Configuration
    .GetSection("JsonWebTokenKeys");

var secretKey = jwtSettings["IssuerSigningKey"]
    ?? throw new InvalidOperationException(
        "JWT signing key is missing.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,

                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(secretKey)),

                ValidateIssuer = true,
                ValidIssuer = jwtSettings["ValidIssuer"],

                ValidateAudience = true,
                ValidAudience = jwtSettings["ValidAudience"],

                ValidateLifetime = true,
                RequireExpirationTime = true,

                ClockSkew = TimeSpan.Zero,

                RoleClaimType = ClaimTypes.Role,
                NameClaimType = ClaimTypes.NameIdentifier
            };
    });

// --------------------------------------------------
// 9. Role-Based Authorization
// --------------------------------------------------

builder.Services.AddAuthorization(options =>
{
    // Only Admin
    options.AddPolicy("AdminOnly", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Admin");
    });

    // Admin OR Manager
    options.AddPolicy("ManagerOrAdmin", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Admin", "Manager");
    });

    // Admin OR Manager OR User
    options.AddPolicy("AllEmployees", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Admin", "Manager", "User");
    });
});

// --------------------------------------------------
// 10. CORS Configuration
// --------------------------------------------------

builder.Services.AddCors(options =>
{
    options.AddPolicy("EnableCORS", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// --------------------------------------------------
// 11. Swagger Configuration
// --------------------------------------------------

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddOpenApi();

builder.Services.AddSwaggerGen();

// --------------------------------------------------
// 12. Build Application
// --------------------------------------------------

var app = builder.Build();

// --------------------------------------------------
// 13. Custom Exception Middleware
// --------------------------------------------------

ExceptionHandlerMiddlewareExtensions
    .UseCustomExceptionHandMethod(app);

// --------------------------------------------------
// 14. HTTP Request Pipeline
// --------------------------------------------------

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseSwagger();

app.UseSwaggerUI();

app.UseHttpsRedirection();

app.UseCors("EnableCORS");

// Authentication must execute before Authorization
app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
