using System.Reflection;
using System.Threading.RateLimiting;
using BattleLogAnalyzer.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi.Models;

// AniGame Battle Log Analyzer (Dec 2026)
// A small web API: upload a battle log saved by the game (SAVE BATTLE LOG) and get back why the battle was won or
// lost, plus what changed in the game data (talent numbers, rules) since that battle.
//   On your PC:  run.bat  ->  http://localhost:5080/  (Swagger: /swagger)
//   Online:      Docker image (Dockerfile) on Render's free plan, set up by render.yaml at the repo root
var builder = WebApplication.CreateBuilder(args);

// Hosts like Render tell the app which port to use in PORT (Render: 10000) and need it on 0.0.0.0.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port)) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

const long MaxUpload = 10 * 1024 * 1024; // two 8 MB logs max per request
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 2 * MaxUpload);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 2 * MaxUpload);

builder.Services.AddSingleton<GameDataService>();
builder.Services.AddSingleton<BattleAnalyzer>();
builder.Services.AddSingleton<LogInbox>();      // logs sent by the game (ANALYZE IN BROWSER), 1 hour in memory
builder.Services.AddSingleton<TalentMatrix>();  // measured 1v1 win rates (data/talent_matrix.csv), when present
builder.Services.AddSingleton<FloorData>();     // campaign floor test (data/floor_sim_*.csv), when present
builder.Services.AddSingleton<TeamSimData>();   // 3v3 win rates (Talent Balancer: data/balance_result.csv), when present
builder.Services.AddSingleton<TalentInsights>(); // 1v1 Matrix, Ranking, Talent wiki and Floor helper tabs
builder.Services.AddSingleton<SimulatorService>(); // Battle Simulator: re-runs a saved battle with the game's battle engine
// The game's CLOUD SAVE login with Google / Discord: secrets come from environment variables (Auth__*, Unity__*)
builder.Services.AddSingleton(sp => new LoginBroker(sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<GameDataService>(),
    new HttpClient { Timeout = TimeSpan.FromSeconds(20) }, sp.GetRequiredService<ILogger<LoginBroker>>()));
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull);

// Anyone may call the API from their own page or tool.
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

// The analysis endpoints are open to everyone online: limit each visitor (IP) to 30 analyses a minute.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("analyze", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    // the Battle Simulator runs up to 500 battles per request: 6 runs a minute per visitor
    o.AddPolicy("simulate", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 6, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// Behind Render's proxy: use the visitor's real IP and https scheme from the X-Forwarded-* headers.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AniGame Battle Log Analyzer",
        Version = "v1",
        Description = "Upload a battle log saved by AniGame (SAVE BATTLE LOG on the battle result screen) to find out why you won or lost. " +
                      "The game data endpoints show the talents and rules as they are now (read from the AniGame project), so the " +
                      "analysis can tell which talents were nerfed or buffed since the battle. The web page is at \"/\".",
    });
    var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseCors();
app.UseRateLimiter();
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Battle Log Analyzer v1");
    c.DocumentTitle = "AniGame Battle Log Analyzer - Swagger";
});
app.UseDefaultFiles();   // wwwroot/index.html at "/"
// The page's files change with every deploy: browsers must check for a new copy (a cheap 304 when unchanged)
// instead of keeping an old app.js for days.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache",
});
app.MapControllers();
app.MapGet("/healthz", () => Results.Text("ok")).ExcludeFromDescription(); // host health check

var data = app.Services.GetRequiredService<GameDataService>();
app.Logger.LogInformation("AniGame data: {Path} ({Status})", data.ProjectPath, data.StatusText());
app.Logger.LogInformation("Listening on {Urls}. The page is at \"/\", Swagger at \"/swagger\".",
    string.IsNullOrWhiteSpace(port) ? "the launch URL (http://localhost:5080 with run.bat)" : $"port {port}");

app.Run();
