using Dapper;
using MemoryLane_D2_MVC.Data;
using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Models;
using System.Data;

namespace MemoryLane_D2_MVC.Repositories
{
    public class AlbumRepository : IAlbumRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public AlbumRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        // Get all albums belonging to the user.
        public async Task<IEnumerable<Album>> GetByUserIdAsync(string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT
                    a.*,
                    (
                        SELECT COUNT(*)
                        FROM Memories m
                        WHERE m.AlbumId = a.Id
                          AND m.UserId = a.UserId
                    ) AS MemoryCount
                FROM Albums a
                WHERE a.UserId = @UserId
                ORDER BY a.Id DESC";

            return await connection.QueryAsync<Album>(
                sql, new { UserId = userId });
        }

        // Get one album belonging to the user.
        public async Task<Album?> GetByIdAsync(int id, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT *
                FROM Albums
                WHERE Id = @Id AND UserId = @UserId";

            return await connection.QueryFirstOrDefaultAsync<Album>(
                sql, new { Id = id, UserId = userId });
        }

        // Get memories currently inside an album.
        public async Task<IEnumerable<Memory>> GetMemoriesByAlbumIdAsync(
            int albumId, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT *
                FROM Memories
                WHERE AlbumId = @AlbumId
                  AND UserId = @UserId
                ORDER BY MemoryDate DESC";

            return await connection.QueryAsync<Memory>(
                sql, new { AlbumId = albumId, UserId = userId });
        }

        // Get existing memories not already inside the selected album.
        public async Task<IEnumerable<Memory>> GetAvailableMemoriesAsync(
            int albumId, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT *
                FROM Memories
                WHERE UserId = @UserId
                  AND (AlbumId IS NULL OR AlbumId <> @AlbumId)
                ORDER BY MemoryDate DESC";

            return await connection.QueryAsync<Memory>(
                sql,
                new
                {
                    AlbumId = albumId,
                    UserId = userId
                });
        }

        // Add selected existing memories to an album.
        public async Task<int> AddMemoriesToAlbumAsync(
            int albumId, string userId, IEnumerable<int> memoryIds)
        {
            var ids = memoryIds
                .Where(id => id > 0)
                .Distinct()
                .ToArray();

            if (ids.Length == 0)
            {
                return 0;
            }

            using var connection = _connectionFactory.CreateConnection();

            if (connection.State != ConnectionState.Open)
            {
                connection.Open();
            }

            using var transaction = connection.BeginTransaction();

            try
            {
                string sql = @"
                    UPDATE Memories
                    SET AlbumId = @AlbumId
                    WHERE Id IN @MemoryIds
                      AND UserId = @UserId
                      AND (AlbumId IS NULL OR AlbumId <> @AlbumId)
                      AND EXISTS
                      (
                          SELECT 1
                          FROM Albums
                          WHERE Id = @AlbumId
                            AND UserId = @UserId
                      )";

                int rows = await connection.ExecuteAsync(
                    sql,
                    new
                    {
                        AlbumId = albumId,
                        UserId = userId,
                        MemoryIds = ids
                    },
                    transaction);

                transaction.Commit();

                return rows;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        // Remove a memory from an album without deleting the memory.
        public async Task<bool> RemoveMemoryFromAlbumAsync(
            int memoryId, int albumId, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                UPDATE Memories
                SET AlbumId = NULL
                WHERE Id = @MemoryId
                  AND AlbumId = @AlbumId
                  AND UserId = @UserId
                  AND EXISTS
                  (
                      SELECT 1
                      FROM Albums
                      WHERE Id = @AlbumId
                        AND UserId = @UserId
                  )";

            int rows = await connection.ExecuteAsync(
                sql,
                new
                {
                    MemoryId = memoryId,
                    AlbumId = albumId,
                    UserId = userId
                });

            return rows > 0;
        }

        // Create a new album.
        public async Task<int> CreateAsync(Album album)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                INSERT INTO Albums (Name, Description, UserId)
                VALUES (@Name, @Description, @UserId);

                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            return await connection.ExecuteScalarAsync<int>(sql, album);
        }

        // Delete album but preserve its memories and photos.
        public async Task<bool> DeleteAsync(int id, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            if (connection.State != ConnectionState.Open)
            {
                connection.Open();
            }

            using var transaction = connection.BeginTransaction();

            try
            {
                string updateSql = @"
                    UPDATE Memories
                    SET AlbumId = NULL
                    WHERE AlbumId = @Id
                      AND UserId = @UserId";

                await connection.ExecuteAsync(
                    updateSql,
                    new
                    {
                        Id = id,
                        UserId = userId
                    },
                    transaction);

                string deleteSql = @"
                    DELETE FROM Albums
                    WHERE Id = @Id
                      AND UserId = @UserId";

                int rows = await connection.ExecuteAsync(
                    deleteSql,
                    new
                    {
                        Id = id,
                        UserId = userId
                    },
                    transaction);

                transaction.Commit();

                return rows > 0;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }
}