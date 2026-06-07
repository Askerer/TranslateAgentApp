using Microsoft.EntityFrameworkCore;
using TranslateAgent.Models;

namespace TranslateAgent.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Glossary> Glossaries => Set<Glossary>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Glossary>(entity =>
        {
            // Term + Domain 組合唯一索引（同領域下不能重複同一術語）
            entity.HasIndex(e => new { e.Term, e.Domain })
                  .IsUnique()
                  .HasDatabaseName("ix_glossaries_term_domain");

            // 常用查詢：依領域撈啟用中的術語
            entity.HasIndex(e => new { e.Domain, e.IsActive })
                  .HasDatabaseName("ix_glossaries_domain_active");
        });
    }
}
