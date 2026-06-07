export interface SubtitleMessage {
  sessionId: string;
  originalText: string;
  translatedText: string;
  sourceLanguage: string;
  targetLanguage: string;
  isFinal: boolean;
  timestamp: string;
}

export interface CreateRoomRequest {
  roomName: string;
  sourceLanguage?: string;
  targetLanguage?: string;
}

export interface CreateRoomResponse {
  sessionId: string;
  roomName: string;
  sourceLanguage: string;
  targetLanguage: string;
  createdAt: string;
}

export interface RoomInfoResponse {
  sessionId: string;
  roomName: string;
  sourceLanguage: string;
  targetLanguage: string;
  participantCount: number;
  createdAt: string;
}

export type ConnectionStatus = 'disconnected' | 'connecting' | 'connected';
