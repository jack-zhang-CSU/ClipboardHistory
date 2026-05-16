using System.Security.Cryptography;
using System.Text;
using System.IO;
using Microsoft.Data.Sqlite;
using ClipboardHistory.Models;

namespace ClipboardHistory.Services;

public class DatabaseService
{
    private readonly string _connectionString;
    private readonly string _dbPath;

    public DatabaseService()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClipboardHistory");
        Directory.CreateDirectory(folder);

        _dbPath = Path.Combine(folder, "clipboard.db");
        _connectionString = $"Data Source={_dbPath}";
        InitDatabase();
    }

    private void InitDatabase()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS ClipboardItems (
                Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                ContentType     INTEGER NOT NULL,
                TextContent     TEXT,
                ImageFileName   TEXT,
                ContentHash     TEXT,
                CreatedAt       TEXT NOT NULL,
                UpdatedAt       TEXT NOT NULL,
                IsPinned        INTEGER NOT NULL DEFAULT 0,
                IsDeleted       INTEGER NOT NULL DEFAULT 0
            );

            CREATE INDEX IF NOT EXISTS IX_ClipboardItems_UpdatedAt
                ON ClipboardItems(UpdatedAt DESC);

            CREATE INDEX IF NOT EXISTS IX_ClipboardItems_IsDeleted
                ON ClipboardItems(IsDeleted);

            CREATE INDEX IF NOT EXISTS IX_ClipboardItems_ContentHash
                ON ClipboardItems(ContentHash);
            """;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 插入新记录，返回自增 Id
    /// </summary>
    public int InsertItem(ClipboardItem item)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO ClipboardItems (ContentType, TextContent, ImageFileName, ContentHash, CreatedAt, UpdatedAt, IsPinned, IsDeleted)
            VALUES (@ContentType, @TextContent, @ImageFileName, @ContentHash, @CreatedAt, @UpdatedAt, @IsPinned, @IsDeleted)
            RETURNING Id;
            """;

        cmd.Parameters.AddWithValue("@ContentType", (int)item.ContentType);
        cmd.Parameters.AddWithValue("@TextContent", (object?)item.TextContent ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ImageFileName", (object?)item.ImageFileName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ContentHash", ComputeHash(item));
        cmd.Parameters.AddWithValue("@CreatedAt", item.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@UpdatedAt", item.UpdatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@IsPinned", item.IsPinned ? 1 : 0);
        cmd.Parameters.AddWithValue("@IsDeleted", item.IsDeleted ? 1 : 0);

        var result = cmd.ExecuteScalar();
        return Convert.ToInt32(result);
    }

    /// <summary>
    /// 更新内容相同记录的时间戳（去重）
    /// </summary>
    public bool TouchExistingItem(ClipboardItem item)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var itemHash = ComputeHash(item);

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE ClipboardItems
            SET UpdatedAt = @UpdatedAt, IsDeleted = 0
            WHERE ContentHash = @ContentHash AND IsDeleted = 0
              AND Id = (
                SELECT Id FROM ClipboardItems
                WHERE ContentHash = @ContentHash AND IsDeleted = 0
                ORDER BY UpdatedAt DESC LIMIT 1
              );
            """;

        cmd.Parameters.AddWithValue("@UpdatedAt", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("@ContentHash", itemHash);

        return cmd.ExecuteNonQuery() > 0;
    }

    /// <summary>
    /// 检查内容是否已存在（去重用）
    /// </summary>
    public ClipboardItem? FindExisting(ClipboardItem item)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var hash = ComputeHash(item);

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, ContentType, TextContent, ImageFileName, CreatedAt, UpdatedAt, IsPinned, IsDeleted
            FROM ClipboardItems
            WHERE ContentHash = @ContentHash AND IsDeleted = 0
            ORDER BY UpdatedAt DESC LIMIT 1;
            """;

        cmd.Parameters.AddWithValue("@ContentHash", hash);

        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            return ReadItem(reader);
        }

        return null;
    }

    /// <summary>
    /// 获取历史记录列表
    /// </summary>
    public List<ClipboardItem> GetHistory(string? keyword = null)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cmd = conn.CreateCommand();
        var sql = """
            SELECT Id, ContentType, TextContent, ImageFileName, CreatedAt, UpdatedAt, IsPinned, IsDeleted
            FROM ClipboardItems
            WHERE IsDeleted = 0
            """;

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            sql += " AND TextContent LIKE @Keyword";
            cmd.Parameters.AddWithValue("@Keyword", $"%{keyword}%");
        }

        sql += " ORDER BY IsPinned DESC, UpdatedAt DESC";

        cmd.CommandText = sql;

        var items = new List<ClipboardItem>();
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            items.Add(ReadItem(reader));
        }

        return items;
    }

    /// <summary>
    /// 软删除单条记录
    /// </summary>
    public void SoftDeleteItem(int id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE ClipboardItems SET IsDeleted = 1 WHERE Id = @Id";
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 设置置顶状态
    /// </summary>
    public void SetPinned(int id, bool isPinned)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE ClipboardItems SET IsPinned = @IsPinned WHERE Id = @Id";
        cmd.Parameters.AddWithValue("@IsPinned", isPinned ? 1 : 0);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 清理过期记录（超过 retentionDays 未更新的非置顶记录）
    /// </summary>
    public int CleanExpired(int retentionDays)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE ClipboardItems
            SET IsDeleted = 1
            WHERE IsDeleted = 0 AND IsPinned = 0 AND UpdatedAt < @Cutoff;
            """;

        cmd.Parameters.AddWithValue("@Cutoff", cutoff.ToString("O"));

        return cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 根据 ContentHash 查找内容相同的记录 ID
    /// </summary>
    public int? FindIdByHash(string contentHash)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id FROM ClipboardItems
            WHERE ContentHash = @ContentHash AND IsDeleted = 0
            ORDER BY UpdatedAt DESC LIMIT 1;
            """;

        cmd.Parameters.AddWithValue("@ContentHash", contentHash);

        var result = cmd.ExecuteScalar();
        return result != null ? Convert.ToInt32(result) : null;
    }

    private static ClipboardItem ReadItem(SqliteDataReader reader)
    {
        return new ClipboardItem
        {
            Id = reader.GetInt32(0),
            ContentType = (ContentType)reader.GetInt32(1),
            TextContent = reader.IsDBNull(2) ? null : reader.GetString(2),
            ImageFileName = reader.IsDBNull(3) ? null : reader.GetString(3),
            CreatedAt = DateTime.Parse(reader.GetString(4)),
            UpdatedAt = DateTime.Parse(reader.GetString(5)),
            IsPinned = reader.GetInt32(6) == 1,
            IsDeleted = reader.GetInt32(7) == 1
        };
    }

    private static string ComputeHash(ClipboardItem item)
    {
        var input = item.ContentType switch
        {
            ContentType.Text => item.TextContent ?? "",
            ContentType.Image => item.ImageFileName ?? "",
            _ => ""
        };

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
