using MemoryLane_D2_MVC.Data;
using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Models;
using MemoryLane_D2_MVC.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MemoryLane.Tests
{
    public class RepositoryTests
    {
        // Creates a separate InMemory database for each test.
        private static ApplicationDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        // Test 1: Add a new album.
        [Fact]
        public async Task AddAsync_ShouldSaveAlbum()
        {
            using var context = CreateContext();

            IRepository<Album> repository = new Repository<Album>(context);

            var album = new Album
            {
                Name = "Travel Memories",
                Description = "My travel photographs",
                UserId = "test-user-1"
            };

            await repository.AddAsync(album);

            var result = await context.Albums.FirstOrDefaultAsync();

            Assert.NotNull(result);
            Assert.Equal("Travel Memories", result.Name);
            Assert.Equal("test-user-1", result.UserId);
        }

        // Test 2: Retrieve all albums.
        [Fact]
        public async Task GetAllAsync_ShouldReturnAllAlbums()
        {
            using var context = CreateContext();

            IRepository<Album> repository = new Repository<Album>(context);

            context.Albums.AddRange(
                new Album
                {
                    Name = "Family Memories",
                    UserId = "test-user-1"
                },
                new Album
                {
                    Name = "University Memories",
                    UserId = "test-user-1"
                }
            );

            await context.SaveChangesAsync();

            var result = await repository.GetAllAsync();

            Assert.Equal(2, result.Count());
        }

        // Test 3: Retrieve an album using its ID.
        [Fact]
        public async Task GetByIdAsync_ShouldReturnCorrectAlbum()
        {
            using var context = CreateContext();

            IRepository<Album> repository = new Repository<Album>(context);

            var album = new Album
            {
                Name = "Birthday Memories",
                UserId = "test-user-1"
            };

            await repository.AddAsync(album);

            var result = await repository.GetByIdAsync(album.Id);

            Assert.NotNull(result);
            Assert.Equal(album.Id, result.Id);
            Assert.Equal("Birthday Memories", result.Name);
        }

        // Test 4: Update an existing album.
        [Fact]
        public async Task UpdateAsync_ShouldUpdateAlbum()
        {
            using var context = CreateContext();

            IRepository<Album> repository = new Repository<Album>(context);

            var album = new Album
            {
                Name = "Old Album Name",
                UserId = "test-user-1"
            };

            await repository.AddAsync(album);

            album.Name = "Updated Album Name";

            await repository.UpdateAsync(album);

            var result = await repository.GetByIdAsync(album.Id);

            Assert.NotNull(result);
            Assert.Equal("Updated Album Name", result.Name);
        }

        // Test 5: Delete an existing album.
        [Fact]
        public async Task DeleteAsync_ShouldRemoveAlbum()
        {
            using var context = CreateContext();

            IRepository<Album> repository = new Repository<Album>(context);

            var album = new Album
            {
                Name = "Album to Delete",
                UserId = "test-user-1"
            };

            await repository.AddAsync(album);

            await repository.DeleteAsync(album);

            var result = await repository.GetByIdAsync(album.Id);

            Assert.Null(result);
        }
    }
}