using Dapper;
using MemoryLane_D2_MVC.Data;
using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Models;
using System.Data;

namespace MemoryLane_D2_MVC.Repositories
{
    public class MemoryRepository : IMemoryRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public MemoryRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        // Load all photos belonging to the retrieved memories
        private async Task LoadPhotosAsync(
            IDbConnection connection,
            IEnumerable<Memory> memories)
        {
            var memoryList = memories.ToList();

            if (!memoryList.Any())
                return;

            string sql = @"
                SELECT Id, MemoryId, ImagePath, CreatedAt
                FROM MemoryPhotos
                WHERE MemoryId IN @MemoryIds
                ORDER BY CreatedAt";

            var photos = await connection.QueryAsync<MemoryPhoto>(
                sql,
                new { MemoryIds = memoryList.Select(m => m.Id).ToArray() });

            var photoGroups = photos.GroupBy(p => p.MemoryId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var memory in memoryList)
            {
                if (photoGroups.TryGetValue(memory.Id, out var memoryPhotos))
                {
                    memory.Photos = memoryPhotos;
                }
            }
        }

        // Get all memories belonging to a user
        public async Task<IEnumerable<Memory>> GetByUserIdAsync(
            string userId, string? search, string? category)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT *
                FROM Memories
                WHERE UserId = @UserId
                AND (@Search IS NULL OR Title LIKE '%' + @Search + '%'
                     OR Story LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR Category = @Category)
                ORDER BY MemoryDate DESC";

            var memories = (await connection.QueryAsync<Memory>(
                sql,
                new
                {
                    UserId = userId,
                    Search = string.IsNullOrWhiteSpace(search) ? null : search,
                    Category = string.IsNullOrWhiteSpace(category) ? null : category
                })).ToList();

            await LoadPhotosAsync(connection, memories);

            return memories;
        }

        // Get categories belonging to a user
        public async Task<IEnumerable<string>> GetCategoriesByUserIdAsync(
            string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT DISTINCT Category
                FROM Memories
                WHERE UserId = @UserId
                ORDER BY Category";

            return await connection.QueryAsync<string>(
                sql, new { UserId = userId });
        }

        // Get one memory by ID and user ID
        public async Task<Memory?> GetByIdAsync(int id, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT *
                FROM Memories
                WHERE Id = @Id AND UserId = @UserId";

            var memory = await connection.QueryFirstOrDefaultAsync<Memory>(
                sql, new { Id = id, UserId = userId });

            if (memory != null)
            {
                await LoadPhotosAsync(connection, new[] { memory });
            }

            return memory;
        }

        // Create a new memory
        public async Task<int> CreateAsync(Memory memory)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                INSERT INTO Memories
                (Title, Story, MemoryDate, Category, Place, ImagePath,
                 IsFavourite, CreatedAt, UserId, AlbumId)
                VALUES
                (@Title, @Story, @MemoryDate, @Category, @Place, @ImagePath,
                 @IsFavourite, @CreatedAt, @UserId, @AlbumId);

                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            var parameters = new
            {
                memory.Title,
                memory.Story,
                memory.MemoryDate,
                memory.Category,
                memory.Place,
                memory.ImagePath,
                IsFavourite = memory.IsFavourite,
                memory.CreatedAt,
                memory.UserId,
                memory.AlbumId
            };

            return await connection.ExecuteScalarAsync<int>(sql, parameters);
        }

        // Update an existing memory
        public async Task<bool> UpdateAsync(Memory memory)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                UPDATE Memories
                SET Title = @Title,
                    Story = @Story,
                    MemoryDate = @MemoryDate,
                    Category = @Category,
                    Place = @Place,
                    ImagePath = @ImagePath,
                    IsFavourite = @IsFavourite,
                    AlbumId = @AlbumId
                WHERE Id = @Id AND UserId = @UserId";

            var parameters = new
            {
                memory.Title,
                memory.Story,
                memory.MemoryDate,
                memory.Category,
                memory.Place,
                memory.ImagePath,
                IsFavourite = memory.IsFavourite,
                memory.AlbumId,
                memory.Id,
                memory.UserId
            };

            int rows = await connection.ExecuteAsync(sql, parameters);

            return rows > 0;
        }

        // Add multiple photos to a memory
        public async Task<bool> AddPhotosAsync(
            int memoryId,
            string userId,
            IEnumerable<MemoryPhoto> photos)
        {
            using var connection = _connectionFactory.CreateConnection();

            // Open connection before starting the transaction
            if (connection.State != ConnectionState.Open)
            {
                connection.Open();
            }

            using var transaction = connection.BeginTransaction();

            try
            {
                string checkSql = @"
                    SELECT COUNT(1)
                    FROM Memories
                    WHERE Id = @MemoryId AND UserId = @UserId";

                int exists = await connection.ExecuteScalarAsync<int>(
                    checkSql,
                    new { MemoryId = memoryId, UserId = userId },
                    transaction);

                if (exists == 0)
                {
                    transaction.Rollback();
                    return false;
                }

                string insertSql = @"
                    INSERT INTO MemoryPhotos (MemoryId, ImagePath, CreatedAt)
                    VALUES (@MemoryId, @ImagePath, @CreatedAt)";

                foreach (var photo in photos)
                {
                    photo.MemoryId = memoryId;

                    await connection.ExecuteAsync(
                        insertSql,
                        new
                        {
                            photo.MemoryId,
                            photo.ImagePath,
                            photo.CreatedAt
                        },
                        transaction);
                }

                transaction.Commit();

                return true;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        // Get photos belonging to a memory owned by the user
        public async Task<IEnumerable<MemoryPhoto>> GetPhotosByMemoryIdAsync(
            int memoryId,
            string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT p.Id, p.MemoryId, p.ImagePath, p.CreatedAt
                FROM MemoryPhotos p
                INNER JOIN Memories m ON p.MemoryId = m.Id
                WHERE p.MemoryId = @MemoryId
                  AND m.UserId = @UserId
                ORDER BY p.CreatedAt";

            return await connection.QueryAsync<MemoryPhoto>(
                sql,
                new { MemoryId = memoryId, UserId = userId });
        }

        // Delete one photo belonging to the user's memory
        public async Task<bool> DeletePhotoAsync(
            int photoId,
            int memoryId,
            string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                DELETE FROM MemoryPhotos
                WHERE Id = @PhotoId
                  AND MemoryId = @MemoryId
                  AND EXISTS
                  (
                      SELECT 1
                      FROM Memories
                      WHERE Memories.Id = MemoryPhotos.MemoryId
                        AND Memories.UserId = @UserId
                  )";

            int rows = await connection.ExecuteAsync(
                sql,
                new
                {
                    PhotoId = photoId,
                    MemoryId = memoryId,
                    UserId = userId
                });

            return rows > 0;
        }

        // Delete a memory
        public async Task<bool> DeleteAsync(int id, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                DELETE FROM Memories
                WHERE Id = @Id AND UserId = @UserId";

            int rows = await connection.ExecuteAsync(
                sql, new { Id = id, UserId = userId });

            return rows > 0;
        }

        // Enable sharing for a memory
        public async Task<Guid?> EnableSharingAsync(int id, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                UPDATE Memories
                SET ShareToken = NEWID(),
                    IsShared = 1
                OUTPUT INSERTED.ShareToken
                WHERE Id = @Id AND UserId = @UserId";

            return await connection.QuerySingleOrDefaultAsync<Guid?>(
                sql,
                new { Id = id, UserId = userId });
        }

        // Disable sharing for a memory
        public async Task<bool> DisableSharingAsync(int id, string userId)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                UPDATE Memories
                SET IsShared = 0,
                    ShareToken = NULL
                WHERE Id = @Id AND UserId = @UserId";

            int rows = await connection.ExecuteAsync(
                sql,
                new { Id = id, UserId = userId });

            return rows > 0;
        }

        // Get a publicly shared memory, including its photos
        public async Task<Memory?> GetSharedMemoryAsync(Guid shareToken)
        {
            using var connection = _connectionFactory.CreateConnection();

            string sql = @"
                SELECT *
                FROM Memories
                WHERE ShareToken = @ShareToken
                  AND IsShared = 1";

            var memory = await connection.QueryFirstOrDefaultAsync<Memory>(
                sql,
                new { ShareToken = shareToken });

            if (memory != null)
            {
                await LoadPhotosAsync(connection, new[] { memory });
            }

            return memory;
        }
    }
}