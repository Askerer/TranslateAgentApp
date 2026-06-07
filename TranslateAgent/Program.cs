using OpenAI.Extensions;
using TranslateAgent.Hubs;
using TranslateAgent.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Services ─────────────────────────────────────────────

builder.Services.AddControllers();

// SignalR：允許接收較大的音訊切片
builder.Services.AddSignalR(options =>
{
    options.MaximumReceiveMessageSize = 512 * 1024; // 512 KB per chunk
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

// Room 管理（Singleton：全 app 共用一份房間表）
builder.Services.AddSingleton<IRoomManager, InMemoryRoomManager>();

// OpenAI SDK（讀取 appsettings.json 的 OpenAI:ApiKey）
builder.Services.AddOpenAIService(settings =>
{
    settings.ApiKey = builder.Configuration["OpenAI:ApiKey"]
        ?? throw new InvalidOperationException("OpenAI:ApiKey is not configured.");
});

// OpenAI 服務封裝
builder.Services.AddSingleton<IOpenAISTTService, OpenAISTTService>();
builder.Services.AddSingleton<IOpenAITranslationService, OpenAITranslationService>();

// 音訊處理管線（Singleton + HostedService 啟動消費者）
builder.Services.AddSingleton<AudioProcessingPipeline>();
builder.Services.AddSingleton<IAudioProcessingPipeline>(sp => sp.GetRequiredService<AudioProcessingPipeline>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<AudioProcessingPipeline>());

// CORS：開發階段允許前端 React dev server
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? new[] { "http://localhost:3000", "http://localhost:5173" };

        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials(); // SignalR 需要
    });
});

var app = builder.Build();

// ── Middleware ────────────────────────────────────────────

app.UseCors("AllowFrontend");
app.UseHttpsRedirection();
app.UseAuthorization();

// ── Endpoints ────────────────────────────────────────────

app.MapControllers();
app.MapHub<TranslationHub>("/hubs/translation");

// Health check
app.MapGet("/health", () => Results.Ok(new
{
    Status = "Healthy",
    Timestamp = DateTimeOffset.UtcNow,
    Version = "1.0.0-phase2"
}));

app.Run();
