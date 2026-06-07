using TranslateAgent.Models;

namespace TranslateAgent.Services;

/// <summary>
/// 音訊處理管線介面。Phase 1 提供 stub 實作，Phase 2 接上 OpenAI。
/// </summary>
public interface IAudioProcessingPipeline
{
    /// <summary>
    /// 將音訊切片排入處理佇列（生產者端）
    /// </summary>
    ValueTask EnqueueAsync(AudioChunkMessage chunk, CancellationToken ct = default);
}
