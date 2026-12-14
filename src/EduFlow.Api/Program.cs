using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using EduFlow.Api.Infrastructure;
using EduFlow.Application;
using EduFlow.Application.Interfaces;
using EduFlow.Infrastructure;
using EduFlow.Infrastructure.Persistence;
using EduFlow.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsDevelopment())
{
    builder.Logging.AddJsonConsole(options =>
    {
        options.IncludeScopes = true;
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        options.UseUtcTimestamp = true;
    });
}

builder.Services.AddMemoryCache();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["correlationId"] = ctx.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddHealthChecks()
    .AddCheck<DbContextReadinessHealthCheck>("database", tags: ["ready"]);

builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
    options.AddPolicy("DefaultCors", policy =>
    {
        if (allowedOrigins is { Length: > 0 })
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders(CorrelationIdMiddleware.HeaderName);
        }
        else
        {
            policy.SetIsOriginAllowed(origin =>
                    Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsLoopback)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders(CorrelationIdMiddleware.HeaderName);
        }
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json";
        var pd = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Limite de Requisições Excedido",
            Detail = "Muitas tentativas realizadas em curto intervalo. Aguarde alguns instantes antes de tentar novamente.",
            Type = "https://httpstatuses.com/429",
            Instance = context.HttpContext.Request.Path
        };
        pd.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
        pd.Extensions["error"] = pd.Detail;
        await context.HttpContext.Response.WriteAsJsonAsync(
            pd,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: token);
    };

    options.AddPolicy("auth", httpContext =>
    {
        var cfg = httpContext.RequestServices.GetRequiredService<IConfiguration>();
        var permitLimit = cfg.GetValue("RateLimiting:AuthPermitLimit", 30);
        var windowSeconds = cfg.GetValue("RateLimiting:AuthWindowSeconds", 60);

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "local",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, permitLimit),
                Window = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
                QueueLimit = 0
            });
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "EduFlow AVA API",
        Version = "v1",
        Description = "Ambiente Virtual de Aprendizagem Modular (.NET 10 + PostgreSQL + Clean Architecture + Plugins + RBAC + LGPD)"
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Informe o token JWT: Bearer {seu_token}"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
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

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration>((options, config) =>
    {
        var jwtSecret = JwtOptionsResolver.ResolveSecretKey(config, builder.Environment.IsProduction());
        var jwtIssuer = string.IsNullOrWhiteSpace(config["Jwt:Issuer"]) ? "EduFlow.Api" : config["Jwt:Issuer"]!;
        var jwtAudience = string.IsNullOrWhiteSpace(config["Jwt:Audience"]) ? "EduFlow.Client" : config["Jwt:Audience"]!;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userIdRaw = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!Guid.TryParse(userIdRaw, out var userId))
                {
                    context.Fail("Identificador de titular ausente ou inválido no token.");
                    return;
                }

                var userRepo = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                var user = await userRepo.GetUserByIdAsync(userId, context.HttpContext.RequestAborted);

                if (user is null || !user.IsActive || user.AnonymizedAt is not null)
                {
                    context.Fail("Conta inativa, revogada ou anonimizada.");
                    return;
                }

                var tokenStamp = context.Principal?.FindFirstValue(JwtOptionsResolver.SecurityStampClaimType);
                if (!string.IsNullOrEmpty(tokenStamp) &&
                    !string.Equals(tokenStamp, user.SecurityStamp, StringComparison.Ordinal))
                {
                    context.Fail("Credencial revogada por atualização de segurança.");
                }
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";

                var pd = new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Não Autenticado",
                    Detail = "Token de acesso ausente, inválido, expirado ou pertencente a conta inativa.",
                    Type = "https://httpstatuses.com/401",
                    Instance = context.Request.Path
                };
                pd.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
                pd.Extensions["error"] = pd.Detail;
                await context.Response.WriteAsJsonAsync(
                    pd,
                    options: null,
                    contentType: "application/problem+json");
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/problem+json";

                var pd = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Acesso Proibido",
                    Detail = "Seu perfil não possui permissão (RBAC) para executar esta operação.",
                    Type = "https://httpstatuses.com/403",
                    Instance = context.Request.Path
                };
                pd.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
                pd.Extensions["error"] = pd.Detail;
                await context.Response.WriteAsJsonAsync(
                    pd,
                    options: null,
                    contentType: "application/problem+json");
            }
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<EduFlowDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    await DbSeeder.SeedAsync(db, hasher);
}

// Ordem canônica do Pipeline HTTP (dotnet-architecture.md §2)
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (builder.Configuration.GetValue("HttpsRedirection:Enabled", false))
{
    app.UseHttpsRedirection();
}

var swaggerEnabled = app.Environment.IsDevelopment() || builder.Configuration.GetValue("Swagger:Enabled", true);
if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "EduFlow AVA API v1");
        c.RoutePrefix = "swagger";
    });
    app.UseReDoc(c =>
    {
        c.DocumentTitle = "EduFlow AVA API — Documentação Executiva (ReDoc)";
        c.SpecUrl("/swagger/v1/swagger.json");
        c.RoutePrefix = "redoc";
    });
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("DefaultCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = HealthCheckResponseWriter.WriteJsonResponseAsync
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = HealthCheckResponseWriter.WriteJsonResponseAsync
});

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = HealthCheckResponseWriter.WriteJsonResponseAsync
});

app.Run();

public partial class Program;
