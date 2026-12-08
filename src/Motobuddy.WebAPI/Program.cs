using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Motobuddy.Services.Database;
using Motobuddy.Services.Recommendations;
using Motobuddy.Services.Services;
using Motobuddy.WebAPI;
using Motobuddy.WebAPI.Filters;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;
var databaseProvider = configuration["Database:Provider"] ?? "SqlServer";
var connection = configuration.GetConnectionString("Motobuddy")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Motobuddy.");
if (databaseProvider == "SqlServer" && configuration["Database:Password"] is { Length: > 0 } databasePassword)
    connection = new SqlConnectionStringBuilder(connection) { Password = databasePassword }.ConnectionString;

builder.Services.AddDbContext<MotobuddyDbContext>(options =>
{
    switch (databaseProvider)
    {
        case "SqlServer":
            options.UseSqlServer(connection, sql => sql.EnableRetryOnFailure());
            break;
        case "Sqlite" when builder.Environment.IsDevelopment():
            options.UseSqlite(connection);
            break;
        default:
            throw new InvalidOperationException("Use SqlServer or select Sqlite in Development.");
    }
});

var tokenOptions = JwtOptions.From(configuration);
builder.Services.AddSingleton(tokenOptions);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IPasswordHasher<Rider>, PasswordHasher<Rider>>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ImageService>();
builder.Services.AddScoped<EvaluationSeed>();
builder.Services.AddSingleton<RecoveryEmail>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<RouteService>();
builder.Services.AddScoped<RideService>();
builder.Services.AddScoped<CommunityService>();
builder.Services.AddScoped<RiderToolsService>();
builder.Services.AddSingleton<ModelCache>();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddScoped<RecommendationJob>();
if (!string.IsNullOrWhiteSpace(configuration["RabbitMq:Host"]))
{
    builder.Services.AddSingleton(TrainingQueue.Configure(configuration));
    builder.Services.AddHostedService<TrainingDispatcher>();
}
else if (builder.Environment.IsDevelopment() && databaseProvider == "Sqlite")
{
    builder.Services.AddHostedService<RecommendationWorker>();
}
builder.Services.AddHttpClient<WeatherService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Weather:BaseUrl"] ?? "https://api.open-meteo.com/");
    client.Timeout = TimeSpan.FromSeconds(8);
});
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<AnalyticsExport>();
builder.Services.AddScoped<SupportService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddSingleton<OsrmDemoRateLimit>();
builder.Services.AddHttpClient<OsrmRoutingService>(client =>
{
    var routingUrl = configuration["Routing:BaseUrl"];
    if (!string.IsNullOrWhiteSpace(routingUrl))
        client.BaseAddress = new Uri(routingUrl.TrimEnd('/') + "/");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("motobuddy.ba/1.0");
    client.Timeout = TimeSpan.FromSeconds(12);
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new()
    {
        ValidIssuer = JwtOptions.Issuer,
        ValidAudience = JwtOptions.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenOptions.Key)),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(15),
        NameClaimType = "sub"
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            if (context.Principal?.Identity is not ClaimsIdentity identity
                || !int.TryParse(identity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
                || !Guid.TryParse(identity.FindFirst(JwtRegisteredClaimNames.Jti)?.Value, out var sessionId)
                || !Guid.TryParse(identity.FindFirst(JwtOptions.CredentialStampClaim)?.Value, out var credentialStamp))
            {
                context.Fail("Invalid account.");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<MotobuddyDbContext>();
            var rider = await db.Riders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive
                && x.CredentialStamp == credentialStamp && !db.RevokedSessions.Any(s => s.Id == sessionId),
                context.HttpContext.RequestAborted);
            if (rider is null)
                context.Fail("Account is unavailable.");
            else
                identity.AddClaim(new Claim(ClaimTypes.Role, rider.Role.ToString()));
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("credentials", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddProblemDetails();
var allowedOrigins = configuration["Cors:AllowedOrigins"]?.Split(',',
    StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()));
}
builder.Services.AddControllers(options => options.Filters.Add<ApiExceptionFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(allowIntegerValues: false)));

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "motobuddy.ba API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
        }] = Array.Empty<string>()
    });
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (allowedOrigins.Length > 0)
    app.UseCors();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MotobuddyDbContext>();
    if (databaseProvider == "Sqlite")
        await DevelopmentDatabase.InitializeSqliteAsync(db, CancellationToken.None);
    else
        await db.Database.MigrateAsync();

    await scope.ServiceProvider.GetRequiredService<CategoryService>().EnsureReferenceDataAsync(CancellationToken.None);

    var email = configuration["Administrator:Email"];
    var password = configuration["Administrator:Password"];
    if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrEmpty(password))
    {
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.BootstrapAdministratorAsync(email.Trim(), password, CancellationToken.None);
    }
    else if (!string.IsNullOrEmpty(email) || !string.IsNullOrEmpty(password))
    {
        throw new InvalidOperationException("Configure both Administrator:Email and Administrator:Password.");
    }
    if (app.Environment.IsDevelopment() && configuration.GetValue<bool>("Evaluation:Seed"))
        await scope.ServiceProvider.GetRequiredService<EvaluationSeed>().RunAsync(CancellationToken.None);
}

await app.RunAsync();
