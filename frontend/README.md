# TranslateAgent 前端

即時語音翻譯字幕 UI — React + TypeScript + Vite

## 前置需求

- [Node.js 18+](https://nodejs.org/)
- 後端 TranslateAgent 已啟動

## 快速啟動

### 1. 安裝依賴

```bash
cd frontend
npm install
```

### 2. 設定後端連線

編輯 `.env`：

```env
VITE_HUB_URL=https://localhost:7071/hubs/translation
```

> 請確認 URL 與後端 `launchSettings.json` 中的 port 一致。

### 3. 啟動開發伺服器

```bash
npm run dev
```

預設開啟 `http://localhost:5173`。

### 4. Production Build

```bash
npm run build
npm run preview
```

產出在 `dist/` 目錄。

## 使用流程

1. **建立會議** — 輸入會議名稱，點擊「🚀 建立會議」
2. **或加入會議** — 輸入 Session ID，點擊「🔗 加入會議」
3. **開始錄音** — 點擊中央 🎙 麥克風按鈕（瀏覽器會請求麥克風權限）
4. **即時字幕** — 音訊每 3 秒自動發送，雙語字幕即時顯示：
   - **淺灰 (Interim)** — 辨識中，尚未翻譯
   - **深色 (Final)** — 辨識＋翻譯完成
5. **靜音** — 點擊 🔊 按鈕切換靜音，防止收錄喇叭回音
6. **離開會議** — 點擊「離開會議」按鈕

## 專案結構

```
frontend/src/
├── hooks/
│   ├── useSignalR.ts         # SignalR 連線、房間管理、字幕接收
│   └── useAudioRecorder.ts   # 麥克風錄音、VAD、靜音控制
├── types.ts                  # TypeScript 型別定義
├── index.css                 # 設計系統 (dark glassmorphism)
├── App.tsx                   # 主元件
└── main.tsx                  # 入口
```

## 環境變數

| 變數 | 預設值 | 說明 |
|------|--------|------|
| `VITE_HUB_URL` | `https://localhost:7071/hubs/translation` | 後端 SignalR Hub URL |

## 技術細節

- **音訊擷取**：`MediaRecorder` + `Web Audio API`，3 秒切片發送
- **VAD**：RMS 音量計算，低於閾值可選擇不發送
- **防回音**：靜音時直接 disable `MediaStreamTrack.enabled`
- **字幕替換**：Interim 字幕在收到對應 Final 時自動被替換
- **SignalR 重連**：`withAutomaticReconnect([0, 2000, 5000, 10000, 30000])`
