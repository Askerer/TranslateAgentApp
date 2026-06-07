# TranslateAgent 後端

企業級即時語音翻譯字幕系統 — .NET 6 Web API + SignalR + OpenAI

## 前置需求

- [.NET 6 SDK](https://dotnet.microsoft.com/download/dotnet/6.0)
- [PostgreSQL 14+](https://www.postgresql.org/download/)
- OpenAI API Key

## 快速啟動

### 1. 設定資料庫連線與 API Key

編輯 `appsettings.json`：

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=translate_agent;Username=postgres;Password=你的密碼"
  },
  "OpenAI": {
    "ApiKey": "sk-xxxxxxxxxxxx"
  }
}
```

> ⚠️ 正式環境建議用 `dotnet user-secrets` 或環境變數管理敏感資訊。

### 2. 建立資料庫

程式啟動時會自動執行 `db.Database.Migrate()` 建表。  
或手動執行：

```bash
dotnet ef database update
```

### 3. 啟動

```bash
cd TranslateAgent
dotnet run
```

預設會監聽：
- `https://localhost:7071`
- `http://localhost:5071`

（實際 port 請參考 `Properties/launchSettings.json`）

## API 端點一覽

### SignalR Hub

| 端點 | 說明 |
|------|------|
| `/hubs/translation` | SignalR 即時通訊 Hub |

**Hub 方法：**

| 方法 | 方向 | 說明 |
|------|------|------|
| `CreateRoom(request)` | Client → Server | 建立翻譯會議房間 |
| `JoinRoom(request)` | Client → Server | 加入既有房間 |
| `LeaveRoom(sessionId)` | Client → Server | 離開房間 |
| `ReceiveAudioAsync(chunk)` | Client → Server | 發送音訊切片 |
| `ReceiveSubtitle` | Server → Client | 接收雙語字幕 |
| `ParticipantJoined` | Server → Client | 有人加入通知 |
| `ParticipantLeft` | Server → Client | 有人離開通知 |

### REST API

| 方法 | 路徑 | 說明 |
|------|------|------|
| `GET` | `/health` | 健康檢查 |
| `GET` | `/api/rooms` | 列出所有房間 |
| `GET` | `/api/rooms/{sessionId}` | 查詢特定房間 |
| `POST` | `/api/rooms` | 建立房間 |
| `DELETE` | `/api/rooms/{sessionId}` | 刪除房間 |
| `GET` | `/api/glossaries?domain=xxx` | 列出術語 |
| `GET` | `/api/glossaries/prompt-hint` | Whisper 引導字串 |
| `GET` | `/api/glossaries/glossary-json` | 翻譯用術語 JSON |
| `POST` | `/api/glossaries/invalidate-cache` | 清除術語快取 |
| `POST` | `/api/webhooks/n8n/glossary-sync` | n8n 術語同步 |

### n8n Webhook 用法

```bash
curl -X POST https://localhost:7071/api/webhooks/n8n/glossary-sync \
  -H "Content-Type: application/json" \
  -d '{
    "items": [
      { "term": "光罩", "translation": "Reticle", "domain": "Semiconductor" },
      { "term": "自動化平台", "translation": "n8n", "domain": "Automation" }
    ]
  }'
```

## 專案結構

```
TranslateAgent/
├── Controllers/
│   ├── RoomsController.cs          # 房間 REST API
│   ├── GlossariesController.cs     # 術語 REST API
│   └── WebhookController.cs        # n8n Webhook
├── Hubs/
│   └── TranslationHub.cs           # SignalR Hub
├── Models/
│   ├── Dtos.cs                     # 收發 DTOs
│   ├── SessionRoom.cs              # 房間實體
│   └── Glossary.cs                 # 術語 EF Core 實體
├── Data/
│   ├── AppDbContext.cs             # EF Core DbContext
│   └── Migrations/                 # EF Core Migrations
├── Services/
│   ├── IRoomManager.cs             # 房間管理介面
│   ├── InMemoryRoomManager.cs      # 記憶體房間管理
│   ├── IAudioProcessingPipeline.cs # 音訊管線介面
│   ├── AudioProcessingPipeline.cs  # Channels 生產者/消費者
│   ├── IOpenAISTTService.cs        # Whisper STT 介面
│   ├── OpenAISTTService.cs         # Whisper 實作
│   ├── IOpenAITranslationService.cs# GPT 翻譯介面
│   ├── OpenAITranslationService.cs # GPT-4o-mini 翻譯實作
│   ├── IGlossaryService.cs         # 術語服務介面
│   └── GlossaryService.cs          # 術語服務 + 快取
├── Program.cs                      # DI + Middleware + Endpoints
└── appsettings.json                # 設定檔
```
