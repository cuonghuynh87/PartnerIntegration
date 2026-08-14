using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using PartnerIntegration.Bff.Configuration;
using PartnerIntegration.Bff.Infrastructure;
using PartnerIntegration.Bff.Messaging;
using PartnerIntegration.Bff.Models;
using PartnerIntegration.Bff.Services;
using PartnerIntegration.Bff.Validation;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// MVC + validation
// ---------------------------------------------------------------------------
builder.Services.AddControllers();
builder.Services.AddScoped<IValidator<PartnerTransaction>, PartnerTransactionValidator>();

// ---------------------------------------------------------------------------
// Partner Verification HTTP client + resilience (retry / timeout / circuit breaker).
//
// AddStandardResilienceHandler (Microsoft.Extensions.Http.Resilience) applies a
// sensible default pipeline: total request timeout, retries with exponential
// backoff + jitter, a per-attempt timeout, and a circuit breaker. We tune the
// retry policy so transient TimeoutExceptions from the mock API are retried.
// ---------------------------------------------------------------------------
var verificationBaseAddress = builder.Configuration["PartnerVerification:BaseAddress"]
                              ?? "http://localhost:8080";

builder.Services.AddHttpClient<IPartnerVerificationService, PartnerVerificationService>(client =>
    {
        client.BaseAddress = new Uri(verificationBaseAddress);
        client.Timeout = TimeSpan.FromSeconds(30);
    })
    .AddStandardResilienceHandler(options =>
    {
        options.Retry.MaxRetryAttempts = 3;
        options.Retry.Delay = TimeSpan.FromMilliseconds(200);
        options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
        options.Retry.UseJitter = true;

        // Per-attempt timeout must be <= total request timeout.
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(25);
    });

// ---------------------------------------------------------------------------
// Messaging: RabbitMQ by default, in-memory when RabbitMq:UseInMemory = true.
// ---------------------------------------------------------------------------
builder.Services.Configure<RabbitMqOptions>(
    builder.Configuration.GetSection(RabbitMqOptions.SectionName));

var useInMemory = builder.Configuration.GetValue<bool>($"{RabbitMqOptions.SectionName}:UseInMemory");
if (useInMemory)
{
    builder.Services.AddSingleton<IMessagePublisher, InMemoryMessagePublisher>();
}
else
{
    builder.Services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();
}

// ---------------------------------------------------------------------------
// Global exception handling (RFC-7807 ProblemDetails).
// ---------------------------------------------------------------------------
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// ---------------------------------------------------------------------------
// Security: JWT bearer authentication.
// ---------------------------------------------------------------------------
var jwt = builder.Configuration.GetSection("Jwt");
var signingKey = jwt["SigningKey"] ?? "dev-only-super-secret-signing-key-change-me-please-32b";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt["Issuer"] ?? "partner-integration-bff",
            ValidAudience = jwt["Audience"] ?? "partner-integration-clients",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey))
        };
    });

builder.Services.AddAuthorization();

// ---------------------------------------------------------------------------
// Swagger with bearer auth support.
// ---------------------------------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Partner Integration BFF", Version = "v1" });

    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    c.AddSecurityDefinition("Bearer", scheme);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });
});

var app = builder.Build();

// ---------------------------------------------------------------------------
// Pipeline
// ---------------------------------------------------------------------------
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Expose the implicit Program class so WebApplicationFactory<Program> works in tests.
public partial class Program;
