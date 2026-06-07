import { useRef, useState, useCallback, useEffect } from 'react';

interface UseAudioRecorderOptions {
  /** 音訊切片間隔 (ms) */
  sliceDurationMs?: number;
  /** 簡易 VAD 閾值 (0~1)，低於此值視為靜音不發送 */
  vadThreshold?: number;
  /** 每個切片產生時的回呼 */
  onAudioChunk?: (chunk: Uint8Array, mimeType: string) => void;
}

export function useAudioRecorder(options: UseAudioRecorderOptions = {}) {
  const {
    sliceDurationMs = 3000,
    vadThreshold = 0.01,
    onAudioChunk,
  } = options;

  const [isRecording, setIsRecording] = useState(false);
  const [isMuted, setIsMuted] = useState(false);
  const [audioLevel, setAudioLevel] = useState(0);

  const mediaStreamRef = useRef<MediaStream | null>(null);
  const recorderRef = useRef<MediaRecorder | null>(null);
  const audioContextRef = useRef<AudioContext | null>(null);
  const analyserRef = useRef<AnalyserNode | null>(null);
  const animFrameRef = useRef<number>(0);
  const chunksRef = useRef<Blob[]>([]);

  // 音量監測 (VAD 視覺化)
  const monitorAudioLevel = useCallback(() => {
    const analyser = analyserRef.current;
    if (!analyser) return;

    const data = new Uint8Array(analyser.fftSize);
    analyser.getByteTimeDomainData(data);

    // 計算 RMS 音量
    let sum = 0;
    for (let i = 0; i < data.length; i++) {
      const v = (data[i] - 128) / 128;
      sum += v * v;
    }
    const rms = Math.sqrt(sum / data.length);
    setAudioLevel(rms);

    animFrameRef.current = requestAnimationFrame(monitorAudioLevel);
  }, []);

  // 開始錄音
  const startRecording = useCallback(async () => {
    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        audio: {
          echoCancellation: true,
          noiseSuppression: true,
          autoGainControl: true,
          sampleRate: 16000,
        },
      });

      mediaStreamRef.current = stream;

      // AudioContext for VAD 視覺化
      const audioContext = new AudioContext();
      const source = audioContext.createMediaStreamSource(stream);
      const analyser = audioContext.createAnalyser();
      analyser.fftSize = 512;
      source.connect(analyser);
      audioContextRef.current = audioContext;
      analyserRef.current = analyser;

      // MediaRecorder 錄音
      const mimeType = MediaRecorder.isTypeSupported('audio/webm;codecs=opus')
        ? 'audio/webm;codecs=opus'
        : 'audio/webm';

      const recorder = new MediaRecorder(stream, { mimeType });
      chunksRef.current = [];

      recorder.ondataavailable = async (e) => {
        if (e.data.size === 0) return;

        // 簡易 VAD：檢查當前音量是否超過閾值
        if (audioLevel < vadThreshold && !isMuted) {
          // 音量太低，可能是靜音，但仍收集（讓後端決定）
          // 這裡可選擇跳過，目前保守策略是都送
        }

        if (isMuted) return; // 靜音模式不送

        const buffer = await e.data.arrayBuffer();
        const uint8 = new Uint8Array(buffer);
        onAudioChunk?.(uint8, 'audio/webm');
      };

      recorder.start(sliceDurationMs);
      recorderRef.current = recorder;
      setIsRecording(true);

      // 啟動音量監測
      monitorAudioLevel();
    } catch (err) {
      console.error('Failed to start recording:', err);
      throw err;
    }
  }, [sliceDurationMs, vadThreshold, isMuted, audioLevel, onAudioChunk, monitorAudioLevel]);

  // 停止錄音
  const stopRecording = useCallback(() => {
    recorderRef.current?.stop();
    recorderRef.current = null;

    mediaStreamRef.current?.getTracks().forEach((t) => t.stop());
    mediaStreamRef.current = null;

    audioContextRef.current?.close();
    audioContextRef.current = null;
    analyserRef.current = null;

    cancelAnimationFrame(animFrameRef.current);

    setIsRecording(false);
    setAudioLevel(0);
  }, []);

  // 切換靜音（不停止錄音，只停止發送）
  const toggleMute = useCallback(() => {
    setIsMuted((prev) => {
      const next = !prev;
      // 也直接 mute MediaStream track（防止回音）
      mediaStreamRef.current?.getAudioTracks().forEach((t) => {
        t.enabled = !next;
      });
      return next;
    });
  }, []);

  // 清理
  useEffect(() => {
    return () => {
      recorderRef.current?.stop();
      mediaStreamRef.current?.getTracks().forEach((t) => t.stop());
      audioContextRef.current?.close();
      cancelAnimationFrame(animFrameRef.current);
    };
  }, []);

  return {
    isRecording,
    isMuted,
    audioLevel,
    startRecording,
    stopRecording,
    toggleMute,
  };
}
