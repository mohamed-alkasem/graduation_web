using System.Text;
using Graduation_Project.Hubs;
using Graduation_Project.Repositories;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.Services;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Data;
using GraduationProject.Models.Identity;
using GraduationProject.Options;
using GraduationProject.Repositories;
using GraduationProject.Repositories.Interfaces;
using GraduationProject.Services;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Secrets are never stored in appsettings.json.
// Local development  -> .NET User Secrets (see README-SECRETS.md)
// Deployment         -> environment variables, e.g. AzureOpenAI__ApiKey / Jwt__SecretKey
// Both sources are added after appsettings*.json so they override it.
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Configuration.AddEnvironmentVariables();

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Cookie auth for MVC
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Auth/Login";
    options.AccessDeniedPath = "/Auth/AccessDenied";
    options.Events.OnRedirectToLogin = ctx =>
    {
        // API requests get 401 instead of redirect
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = 401;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = 403;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// JWT authentication for API
var jwtKey = builder.Configuration["Jwt:SecretKey"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException(
        "Jwt:SecretKey is missing. Set it via User Secrets locally " +
        "(dotnet user-secrets set \"Jwt:SecretKey\" \"...\") or the Jwt__SecretKey " +
        "environment variable in deployment. See README-SECRETS.md.");
}
builder.Services.AddAuthentication()
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddCors(options =>
{
    options.AddPolicy("FlutterApp", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.Configure<AzureOpenAiOptions>(
    builder.Configuration.GetSection(AzureOpenAiOptions.SectionName));

builder.Services.Configure<MatchWeightsOptions>(
    builder.Configuration.GetSection(MatchWeightsOptions.SectionName));

// Fail fast on unusable weights rather than silently skewing every match score.
builder.Configuration
    .GetSection(MatchWeightsOptions.SectionName)
    .Get<MatchWeightsOptions>()
    ?.Validate();

builder.Services.AddSignalR();

builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

builder.Services.AddScoped<IStudentRepository, StudentRepository>();
builder.Services.AddScoped<ICompanyRepository, CompanyRepository>();
builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<IOpportunityRepository, OpportunityRepository>();
builder.Services.AddScoped<IApplicationRepository, ApplicationRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<ISkillRepository, SkillRepository>();
builder.Services.AddScoped<IMessageRepository, MessageRepository>();

builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ICompanyService, CompanyService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<IOpportunityService, OpportunityService>();
builder.Services.AddScoped<IApplicationService, ApplicationService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
// Discards AI call telemetry. The live-verification harness swaps in a recording
// implementation; the web application records nothing.
builder.Services.AddSingleton<IAiCallObserver, NullAiCallObserver>();

builder.Services.AddScoped<IAiEvaluationService, AiEvaluationService>();
builder.Services.AddScoped<IMatchScoreCalculator, MatchScoreCalculator>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IFileService, FileService>();
builder.Services.AddScoped<ICvTextExtractorService, CvTextExtractorService>();
builder.Services.AddScoped<IPdfService, PdfService>();
builder.Services.AddScoped<IMessageService, MessageService>();
builder.Services.AddScoped<IAccountDeletionService, AccountDeletionService>();
builder.Services.AddScoped<JwtService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await DbSeeder.SeedRolesAsync(services);
}

// Log the effective AI and matching configuration once, so the values actually in use at
// runtime can be verified rather than inferred from appsettings.json. The API key is
// reported only as present/missing, never echoed.
{
    var startupLogger = app.Services.GetRequiredService<ILoggerFactory>()
        .CreateLogger("Startup.EffectiveConfiguration");

    var ai = app.Services.GetRequiredService<IOptions<AzureOpenAiOptions>>().Value;

    startupLogger.LogInformation(
        "Azure OpenAI configuration: Endpoint={Endpoint}, Deployment={Deployment}, " +
        "Temperature={Temperature}, MaxOutputTokens={MaxOutputTokens}, " +
        "MaxRetries={MaxRetries}, TimeoutSeconds={TimeoutSeconds}, ApiKeyPresent={ApiKeyPresent}",
        ai.Endpoint,
        ai.DeploymentName,
        ai.Temperature,
        ai.MaxOutputTokens,
        ai.MaxRetries,
        ai.TimeoutSeconds,
        !string.IsNullOrWhiteSpace(ai.ApiKey));

    var weights = app.Services.GetRequiredService<IOptions<MatchWeightsOptions>>().Value;

    startupLogger.LogInformation(
        "Match score weights: TechnicalSkillFit={Technical}, ProjectQuality={Quality}, " +
        "DomainRelevance={Domain}, Sum={Sum}",
        weights.TechnicalSkillFit,
        weights.ProjectQuality,
        weights.DomainRelevance,
        weights.Sum());
}

app.MapHub<ChatHub>("/chatHub");

app.UseHttpsRedirection();

// Uploaded CVs must never be served as static files. A CV carries the candidate's
// name, e-mail and phone in full, so a direct link would defeat Anonymous Mode
// regardless of what the screening projection masks. Every CV fetch has to go
// through ApplicationsController.DownloadCv, which checks participation and blind
// stage. This guard runs before UseStaticFiles so the file handler never sees the
// request.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads/cvs", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next();
});

app.UseStaticFiles();

app.UseRouting();

app.UseCors("FlutterApp");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapControllers();

app.Run();
