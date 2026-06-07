using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TranslateAgent.Models;

/// <summary>
/// 企業術語表實體
/// </summary>
[Table("glossaries")]
public sealed class Glossary
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    /// <summary>原始術語 (e.g. "光罩")</summary>
    [Required]
    [MaxLength(200)]
    [Column("term")]
    public string Term { get; set; } = default!;

    /// <summary>翻譯結果 (e.g. "Reticle")</summary>
    [Required]
    [MaxLength(500)]
    [Column("translation")]
    public string Translation { get; set; } = default!;

    /// <summary>領域/分類 (e.g. "Semiconductor", "Automation")</summary>
    [MaxLength(100)]
    [Column("domain")]
    public string? Domain { get; set; }

    /// <summary>是否啟用</summary>
    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    /// <summary>建立時間</summary>
    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>最後更新時間</summary>
    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
