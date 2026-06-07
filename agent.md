# 專案實作規格書：企業級即時語音對話翻譯系統 (Sidecar Subtitle App) - OpenAI 架構版

## 1. 專案概述 (Project Overview)
本專案旨在開發一個「旁路輔助型 (Sidecar)」的網頁端即時翻譯字幕應用。
使用者在使用第三方通訊軟體（如 Teams、Google Meet）進行跨國會議時，開啟本系統網頁。系統擷取麥克風音訊，後端透過 **OpenAI API** 即時進行「語音轉文字 (STT)」與「機器翻譯 (MT)」，並將雙語字幕推播至雙方畫面上。本系統不處理 VoIP 通話，專注於提供極低延遲，且能透過 Prompt 動態注入「企業專屬術語（Glossary）」的高精準度翻譯。

## 2. 技術堆疊 (Technology Stack)
* **前端 (Frontend):** React (TypeScript), Web Audio API (擷取麥克風音訊)
* **後端 (Backend):** .NET 8 (C#) Web API
* **即時通訊 (Real-time Comm):** ASP.NET Core SignalR
* **資料庫 (Database):** PostgreSQL (儲存企業術語庫及會話紀錄) + Redis (快取字典檔)
* **AI 服務整合 (OpenAI Ecosystem):**
    * **STT (語音辨識):** OpenAI `whisper-1` 模型。依賴 API 的 `prompt` 參數動態注入企業術語引導辨識。
    * **Translation (翻譯):** OpenAI `gpt-4o-mini` 模型。透過 System Prompt 動態注入術語對照表進行強制替換。
* **自動化整合 (Automation):** 提供 RESTful Webhook，預留給 n8n 工作流程自動同步 PostgreSQL 內的術語更新。

## 3. 系統架構與資料流 (Architecture & Data Flow)
1.  **連線建立:** 前端透過 SignalR 連線至 .NET 8，加入對應的會議群組 (`SessionId`)。
2.  **音訊擷取與 VAD:** 前端利用 Web Audio API 結合輕量 VAD (語音活動偵測)，在有講話時將音訊切片轉為二進位資料發送至後端。
3.  **AI 處理管線 (.NET 後端):**
    * **STT 階段:** 從快取取得會議術語（例：`"n8n, OPC, BSIM-CMG"`），放入 Whisper API 的 `prompt` 參數發出請求。
    * **MT 階段:** 將 Whisper 回傳的原文，連同中英術語對照表（JSON 或 Markdown 格式）放入 GPT-4o-mini 的 `System Message` 中要求精準翻譯。
4.  **字幕推播:** 後端將 `[原文, 譯文]` 透過 SignalR 路由派發給前端對應語系的 Client。

## 4. 核心功能模組 (Core Modules)

### Phase 1: 基礎架構與即時通訊 (Infrastructure & SignalR)
* [ ] 建立 .NET 8 Web API 專案，設定 CORS 與 SignalR Hub (`TranslationHub`)。
* [ ] 實作 Room Management 機制：處理會議建立、加入與連線中斷。
* [ ] 定義 SignalR 收發 DTOs：`ReceiveAudioAsync` 與 `BroadcastSubtitleAsync`。

### Phase 2: OpenAI 服務整合 (OpenAI Pipeline)
* [ ] 實作 `IOpenAISTTService`：封裝 Whisper API 呼叫，處理音訊轉檔 (如需轉為 WebM/WAV) 與傳遞 `prompt` 引導參數。
* [ ] 實作 `IOpenAITranslationService`：封裝 GPT-4o-mini API，設計強健的 System Prompt 範本，確保模型僅輸出翻譯結果，不產生多餘對話。
* [ ] 在 `TranslationHub` 內建立非同步流水線處理 STT -> MT 的連續呼叫。

### Phase 3: 術語庫與資料庫管理 (Terminology Management)
* [ ] 建立 PostgreSQL EF Core Schema：包含 `Glossary` (Id, Term, Translation, Domain, IsActive)。
* [ ] 實作快取機制 (IMemoryCache) 以降低 DB 查詢延遲。
* [ ] 建立 `POST /api/webhooks/n8n/glossary-sync` 端點，供 n8n 工作流程寫入最新術語。

### Phase 4: 前端實作 (React Frontend)
* [ ] 實作麥克風權限請求與音訊串流擷取邏輯。
* [ ] 實作雙語字幕 UI，區分 Interim (辨識中/淺灰) 與 Final (最終翻譯/深色) 狀態。
* [ ] 實作硬體靜音按鈕，避免收錄到喇叭播放出來的聲音 (防回音迴圈)。

## 5. 給 AI 開發代理的專屬實作指示 (Directives for AI Agent)
1. **Prompt Engineering 實作細節:** * 呼叫 Whisper 時，請實作動態組合 `prompt` 字串的邏輯。
   * 呼叫 GPT-4o-mini 時，System Instruction 必須包含如：「你是一個專業口譯員，請依照此字典翻譯：{"光罩": "Reticle", "自動化平台": "n8n"}，僅回傳翻譯結果，勿包含任何其他文字」。
2. **串流與記憶體管理 (.NET 8):** 處理高頻率 SignalR 音訊接收時，請善用 `System.Threading.Channels` 建立生產者/消費者模型，避免阻塞 SignalR Worker Threads 與記憶體溢位。
3. **介面抽離:** 請將 OpenAI 的串接邏輯嚴格封裝在 Interface 後方，確保主邏輯 (SignalR Hub) 不直接依賴 HttpClient，以便於後續撰寫單元測試。