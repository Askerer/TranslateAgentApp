import { useState, useRef, useEffect, useCallback } from 'react';
import { useSignalR } from './hooks/useSignalR';
import { useAudioRecorder } from './hooks/useAudioRecorder';
import type { SubtitleMessage } from './types';

function App() {
  const {
    status,
    subtitles,
    currentRoom,
    connect,
    disconnect,
    createRoom,
    joinRoom,
    leaveRoom,
    sendAudio,
  } = useSignalR();

  const [roomName, setRoomName] = useState('');
  const [joinSessionId, setJoinSessionId] = useState('');
  const subtitleEndRef = useRef<HTMLDivElement>(null);

  // 音訊切片回呼
  const handleAudioChunk = useCallback(
    (chunk: Uint8Array, mimeType: string) => {
      sendAudio(chunk, mimeType);
    },
    [sendAudio]
  );

  const {
    isRecording,
    isMuted,
    audioLevel,
    startRecording,
    stopRecording,
    toggleMute,
  } = useAudioRecorder({
    sliceDurationMs: 3000,
    vadThreshold: 0.01,
    onAudioChunk: handleAudioChunk,
  });

  // 自動捲動到最新字幕
  useEffect(() => {
    subtitleEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [subtitles]);

  // ── Handlers ───────────────────────────────────────

  const handleCreateRoom = async () => {
    if (!roomName.trim()) return;
    await connect();
    // 等連線建立後再建房間
    setTimeout(async () => {
      await createRoom({ roomName: roomName.trim() });
      setRoomName('');
    }, 500);
  };

  const handleJoinRoom = async () => {
    if (!joinSessionId.trim()) return;
    await connect();
    setTimeout(async () => {
      await joinRoom(joinSessionId.trim());
      setJoinSessionId('');
    }, 500);
  };

  const handleLeaveRoom = async () => {
    stopRecording();
    await leaveRoom();
  };

  const handleToggleRecording = async () => {
    if (isRecording) {
      stopRecording();
    } else {
      await startRecording();
    }
  };

  const formatTime = (timestamp: string) => {
    return new Date(timestamp).toLocaleTimeString('zh-TW', {
      hour: '2-digit',
      minute: '2-digit',
      second: '2-digit',
    });
  };

  // ── Render ─────────────────────────────────────────

  return (
    <>
      <div className="app-bg" />
      <div className="app-container">
        {/* Header */}
        <header className="glass-card app-header" id="app-header">
          <div className="app-header__brand">
            <div className="app-header__icon">🌐</div>
            <div>
              <h1 className="app-header__title">TranslateAgent</h1>
              <p className="app-header__subtitle">即時語音翻譯字幕系統</p>
            </div>
          </div>
          <div className="app-header__status">
            <span
              className={`status-dot ${
                status === 'connected'
                  ? isRecording
                    ? 'status-dot--recording'
                    : 'status-dot--connected'
                  : ''
              }`}
            />
            <span>
              {status === 'connected'
                ? isRecording
                  ? '錄音中'
                  : '已連線'
                : status === 'connecting'
                ? '連線中...'
                : '未連線'}
            </span>
          </div>
        </header>

        {/* Room Controls - show when not in room */}
        {!currentRoom && (
          <section className="glass-card room-controls" id="room-controls">
            <div className="room-controls__row">
              <input
                id="input-room-name"
                className="input-field"
                type="text"
                placeholder="會議名稱 (e.g. Q3 Review)"
                value={roomName}
                onChange={(e) => setRoomName(e.target.value)}
                onKeyDown={(e) => e.key === 'Enter' && handleCreateRoom()}
              />
              <button
                id="btn-create-room"
                className="btn btn--primary"
                onClick={handleCreateRoom}
                disabled={!roomName.trim() || status === 'connecting'}
              >
                🚀 建立會議
              </button>
            </div>
            <div className="room-controls__row">
              <input
                id="input-session-id"
                className="input-field"
                type="text"
                placeholder="輸入 Session ID 加入既有會議"
                value={joinSessionId}
                onChange={(e) => setJoinSessionId(e.target.value)}
                onKeyDown={(e) => e.key === 'Enter' && handleJoinRoom()}
              />
              <button
                id="btn-join-room"
                className="btn btn--secondary"
                onClick={handleJoinRoom}
                disabled={!joinSessionId.trim() || status === 'connecting'}
              >
                🔗 加入會議
              </button>
            </div>
          </section>
        )}

        {/* Room Active View */}
        {currentRoom && (
          <>
            {/* Room Info */}
            <div
              style={{
                display: 'flex',
                justifyContent: 'space-between',
                alignItems: 'center',
                padding: '0 4px',
              }}
            >
              <div className="room-badge">
                <span>🏷️ {currentRoom.roomName}</span>
                <span className="room-badge__id">{currentRoom.sessionId.slice(0, 8)}...</span>
                <span>
                  {currentRoom.sourceLanguage} → {currentRoom.targetLanguage}
                </span>
              </div>
              <button id="btn-leave-room" className="btn btn--danger" onClick={handleLeaveRoom}>
                離開會議
              </button>
            </div>

            {/* Audio Controls */}
            <section className="glass-card audio-controls" id="audio-controls">
              <div className="audio-controls__buttons">
                <button
                  id="btn-mute"
                  className={`btn btn--mute ${isMuted ? 'btn--mute--active' : ''}`}
                  onClick={toggleMute}
                  disabled={!isRecording}
                  title={isMuted ? '取消靜音' : '靜音 (防回音)'}
                >
                  {isMuted ? '🔇' : '🔊'}
                </button>

                <button
                  id="btn-record"
                  className={`btn btn--record ${isRecording ? 'btn--record--active' : ''}`}
                  onClick={handleToggleRecording}
                  title={isRecording ? '停止錄音' : '開始錄音'}
                >
                  {isRecording ? '⏹' : '🎙'}
                </button>
              </div>

              {/* Audio Level Visualizer */}
              <div className="audio-controls__visualizer">
                <AudioVisualizer level={audioLevel} isActive={isRecording && !isMuted} />
              </div>

              <p className="audio-controls__info">
                {isRecording
                  ? isMuted
                    ? '🔇 已靜音 — 不會發送音訊'
                    : '🎤 錄音中 — 音訊每 3 秒自動發送'
                  : '按下麥克風按鈕開始錄音'}
              </p>
            </section>

            {/* Subtitle Panel */}
            <section className="glass-card subtitle-panel" id="subtitle-panel">
              <div className="subtitle-panel__title">雙語字幕</div>

              <div className="subtitle-list">
                {subtitles.length === 0 ? (
                  <div className="empty-state">
                    <div className="empty-state__icon">💬</div>
                    <p className="empty-state__text">開始錄音後，翻譯字幕會顯示在這裡</p>
                  </div>
                ) : (
                  subtitles.map((sub, i) => (
                    <SubtitleItem key={`${sub.timestamp}-${i}`} subtitle={sub} formatTime={formatTime} />
                  ))
                )}
                <div ref={subtitleEndRef} />
              </div>
            </section>
          </>
        )}

        {/* Disconnected footer */}
        {!currentRoom && status === 'disconnected' && (
          <div style={{ textAlign: 'center', padding: '20px', color: 'var(--text-muted)', fontSize: '0.82rem' }}>
            建立或加入會議以開始即時翻譯
          </div>
        )}
      </div>
    </>
  );
}

// ── SubtitleItem Component ─────────────────────────────

function SubtitleItem({
  subtitle,
  formatTime,
}: {
  subtitle: SubtitleMessage;
  formatTime: (t: string) => string;
}) {
  return (
    <div className={`subtitle-item ${!subtitle.isFinal ? 'subtitle-item--interim' : ''}`}>
      <div className="subtitle-item__original">{subtitle.originalText}</div>
      {subtitle.translatedText && (
        <div className="subtitle-item__translated">{subtitle.translatedText}</div>
      )}
      <div className="subtitle-item__meta">
        <span
          className={`subtitle-item__badge ${
            subtitle.isFinal ? 'subtitle-item__badge--final' : 'subtitle-item__badge--interim'
          }`}
        >
          {subtitle.isFinal ? 'Final' : 'Interim'}
        </span>
        <span>{formatTime(subtitle.timestamp)}</span>
      </div>
    </div>
  );
}

// ── AudioVisualizer Component ──────────────────────────

function AudioVisualizer({ level, isActive }: { level: number; isActive: boolean }) {
  const barCount = 40;
  const normalizedLevel = Math.min(level * 8, 1); // 放大並 clamp

  return (
    <div
      style={{
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        gap: '2px',
        height: '100%',
        padding: '8px 12px',
      }}
    >
      {Array.from({ length: barCount }, (_, i) => {
        const distance = Math.abs(i - barCount / 2) / (barCount / 2);
        const height = isActive
          ? Math.max(4, (1 - distance * 0.6) * normalizedLevel * 48 + Math.random() * 4)
          : 4;

        return (
          <div
            key={i}
            style={{
              width: '3px',
              height: `${height}px`,
              borderRadius: '2px',
              background: isActive
                ? `linear-gradient(to top, var(--accent-blue), var(--accent-cyan))`
                : 'var(--text-muted)',
              opacity: isActive ? 0.6 + normalizedLevel * 0.4 : 0.2,
              transition: 'height 100ms ease, opacity 200ms ease',
            }}
          />
        );
      })}
    </div>
  );
}

export default App;
