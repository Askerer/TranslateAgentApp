import { useRef, useCallback, useState, useEffect } from 'react';
import * as signalR from '@microsoft/signalr';
import type {
  ConnectionStatus,
  SubtitleMessage,
  CreateRoomRequest,
  CreateRoomResponse,
  RoomInfoResponse,
} from '../types';

const HUB_URL = import.meta.env.VITE_HUB_URL ?? 'https://localhost:7071/hubs/translation';

export function useSignalR() {
  const connectionRef = useRef<signalR.HubConnection | null>(null);
  const [status, setStatus] = useState<ConnectionStatus>('disconnected');
  const [subtitles, setSubtitles] = useState<SubtitleMessage[]>([]);
  const [currentRoom, setCurrentRoom] = useState<RoomInfoResponse | null>(null);

  // 建立連線
  const connect = useCallback(async () => {
    if (connectionRef.current?.state === signalR.HubConnectionState.Connected) return;

    setStatus('connecting');

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL)
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Information)
      .build();

    // 監聽字幕
    connection.on('ReceiveSubtitle', (subtitle: SubtitleMessage) => {
      setSubtitles((prev) => {
        // 如果是 final，替換掉同一批的 interim
        if (subtitle.isFinal) {
          const filtered = prev.filter(
            (s) =>
              !(
                !s.isFinal &&
                s.originalText === subtitle.originalText &&
                s.sessionId === subtitle.sessionId
              )
          );
          return [...filtered, subtitle];
        }
        return [...prev, subtitle];
      });
    });

    // 監聽參與者事件
    connection.on('ParticipantJoined', (connectionId: string) => {
      console.log('Participant joined:', connectionId);
    });

    connection.on('ParticipantLeft', (connectionId: string) => {
      console.log('Participant left:', connectionId);
    });

    // 重連事件
    connection.onreconnecting(() => setStatus('connecting'));
    connection.onreconnected(() => setStatus('connected'));
    connection.onclose(() => {
      setStatus('disconnected');
      setCurrentRoom(null);
    });

    try {
      await connection.start();
      connectionRef.current = connection;
      setStatus('connected');
    } catch (err) {
      console.error('SignalR connection failed:', err);
      setStatus('disconnected');
    }
  }, []);

  // 斷線
  const disconnect = useCallback(async () => {
    if (connectionRef.current) {
      await connectionRef.current.stop();
      connectionRef.current = null;
    }
    setStatus('disconnected');
    setCurrentRoom(null);
  }, []);

  // 建立房間
  const createRoom = useCallback(async (request: CreateRoomRequest) => {
    const conn = connectionRef.current;
    if (!conn || conn.state !== signalR.HubConnectionState.Connected) return null;

    const response: CreateRoomResponse = await conn.invoke('CreateRoom', request);
    const roomInfo: RoomInfoResponse = {
      sessionId: response.sessionId,
      roomName: response.roomName,
      sourceLanguage: response.sourceLanguage,
      targetLanguage: response.targetLanguage,
      participantCount: 1,
      createdAt: response.createdAt,
    };
    setCurrentRoom(roomInfo);
    setSubtitles([]);
    return roomInfo;
  }, []);

  // 加入房間
  const joinRoom = useCallback(async (sessionId: string) => {
    const conn = connectionRef.current;
    if (!conn || conn.state !== signalR.HubConnectionState.Connected) return null;

    const roomInfo: RoomInfoResponse | null = await conn.invoke('JoinRoom', {
      sessionId,
    });
    if (roomInfo) {
      setCurrentRoom(roomInfo);
      setSubtitles([]);
    }
    return roomInfo;
  }, []);

  // 離開房間
  const leaveRoom = useCallback(async () => {
    const conn = connectionRef.current;
    if (!conn || !currentRoom) return;

    await conn.invoke('LeaveRoom', currentRoom.sessionId);
    setCurrentRoom(null);
    setSubtitles([]);
  }, [currentRoom]);

  // 發送音訊
  const sendAudio = useCallback(
    async (audioData: Uint8Array, mimeType: string = 'audio/webm') => {
      const conn = connectionRef.current;
      if (!conn || !currentRoom || conn.state !== signalR.HubConnectionState.Connected) return;

      await conn.invoke('ReceiveAudioAsync', {
        sessionId: currentRoom.sessionId,
        audioData: Array.from(audioData),
        mimeType,
      });
    },
    [currentRoom]
  );

  // 清理
  useEffect(() => {
    return () => {
      connectionRef.current?.stop();
    };
  }, []);

  return {
    status,
    subtitles,
    currentRoom,
    connect,
    disconnect,
    createRoom,
    joinRoom,
    leaveRoom,
    sendAudio,
  };
}
