using Microsoft.EntityFrameworkCore;
using OpenAI.Extensions;
using TranslateAgent.Data;
using TranslateAgent.Hubs;
using TranslateAgent.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Services ─────────────────────────────────────────────

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "TranslateAgent API", Version = "v1" });
});

// SignalR：允許接收較大的音訊切片
builder.Services.AddSignalR(options =>
{
    options.MaximumReceiveMessageSize = 512 * 1024; // 512 KB per chunk
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

// Room 管理（Singleton：全 app 共用一份房間表）
builder.Services.AddSingleton<IRoomManager, InMemoryRoomManager>();

// PostgreSQL + EF Core
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// 記憶體快取（術語庫）
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IGlossaryService, GlossaryService>();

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

// 自動建立/遷移資料庫（開發用，正式環境應改用 dotnet ef migrate）
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// ── Middleware ────────────────────────────────────────────

app.UseCors("AllowFrontend");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "TranslateAgent v1"));
}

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
    Version = "1.0.0-phase3"
}));

app.Run();
