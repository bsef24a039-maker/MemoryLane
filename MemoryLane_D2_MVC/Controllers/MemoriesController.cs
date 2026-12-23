
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Models;
using MemoryLane_D2_MVC.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.StaticFiles;
using System.Security.Claims;

namespace MemoryLane_D2_MVC.Controllers;

[Authorize]
public class MemoriesController : Controller
{
    private readonly IMemoryRepository _memoryRepository;
    private readonly IAlbumRepository _albumRepository;
    private readonly BlobContainerClient _blobContainer;
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly IMemoryCache _cache;

    private const string LastCategoryKey = "LastMemoryCategory_";
    private const long MaxPhotoSize = 5 * 1024 * 1024;

    private static readonly string[] AllowedPhotoExtensions =
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public MemoriesController(
        IMemoryRepository memoryRepository,
        IAlbumRepository albumRepository,
        BlobContainerClient blobContainer,
        IHubContext<NotificationHub> hubContext,
        IMemoryCache cache)
    {
        _memoryRepository = memoryRepository;
        _albumRepository = albumRepository;
        _blobContainer = blobContainer;
        _hubContext = hubContext;
        _cache = cache;
    }

    private string UserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private string CategoryCacheKey =>
        "MemoryCategories_" + UserId;

    private async Task LoadAlbums()
    {
        ViewBag.Albums =
            await _albumRepository.GetByUserIdAsync(UserId);
    }

    // Display all memories and On This Day flashbacks
    public async Task<IActionResult> Index(
        string? search, string? category)
    {
        string sessionKey = LastCategoryKey + UserId;

        if (category == null)
        {
            category = HttpContext.Session.GetString(sessionKey);
        }
        else if (string.IsNullOrWhiteSpace(category))
        {
            HttpContext.Session.Remove(sessionKey);
        }
        else
        {
            HttpContext.Session.SetString(sessionKey, category);
        }

        ViewBag.Search = search;
        ViewBag.Category = category;

        ViewBag.Categories = await _cache.GetOrCreateAsync(
            CategoryCacheKey,
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow =
                    TimeSpan.FromMinutes(10);

                return (await _memoryRepository
                    .GetCategoriesByUserIdAsync(UserId)).ToList();
            });

        var memories = await _memoryRepository.GetByUserIdAsync(
            UserId, search, category);

        var today = DateTime.Today;

        var allUserMemories = await _memoryRepository.GetByUserIdAsync(
            UserId, null, null);

        var flashbackMemories = allUserMemories
            .Where(m =>
                m.MemoryDate.Month == today.Month &&
                m.MemoryDate.Day == today.Day &&
                m.MemoryDate.Year < today.Year)
            .OrderByDescending(m => m.MemoryDate)
            .ToList();

        ViewBag.OnThisDayMemories = flashbackMemories;

        return View("Index", memories);
    }

    // Display memories in chronological timeline
    public async Task<IActionResult> Timeline()
    {
        var memories = await _memoryRepository.GetByUserIdAsync(
            UserId, null, null);

        var timelineMemories = memories
            .OrderByDescending(m => m.MemoryDate)
            .ThenByDescending(m => m.CreatedAt)
            .ToList();

        return View("Timeline", timelineMemories);
    }

    // Display favourite memories
    public async Task<IActionResult> Favourites()
    {
        var memories = await _memoryRepository.GetByUserIdAsync(
            UserId, null, null);

        var favouriteMemories = memories
            .Where(m => m.IsFavourite)
            .OrderByDescending(m => m.MemoryDate)
            .ThenByDescending(m => m.CreatedAt)
            .ToList();

        return View("Favourites", favouriteMemories);
    }

    // Add or remove a memory from favourites
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleFavourite(int id)
    {
        var item = await _memoryRepository.GetByIdAsync(id, UserId);

        if (item == null)
            return NotFound();

        item.IsFavourite = !item.IsFavourite;

        await _memoryRepository.UpdateAsync(item);

        TempData["Message"] = item.IsFavourite
            ? "Memory added to favourites."
            : "Memory removed from favourites.";

        return RedirectToAction(nameof(Index));
    }

    // Enable sharing for a memory
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnableSharing(int id)
    {
        var item = await _memoryRepository.GetByIdAsync(id, UserId);

        if (item == null)
            return NotFound();

        var shareToken = await _memoryRepository.EnableSharingAsync(
            id, UserId);

        if (shareToken == null)
            return NotFound();

        string? shareLink = Url.Action(
            nameof(Shared),
            "Memories",
            new { shareToken = shareToken.Value },
            Request.Scheme);

        TempData["ShareLink"] = shareLink;
        TempData["Message"] =
            "Your memory is now shared. Copy the link to share it.";

        return RedirectToAction(nameof(Index));
    }

    // Disable sharing for a memory
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DisableSharing(int id)
    {
        var result = await _memoryRepository.DisableSharingAsync(
            id, UserId);

        if (!result)
            return NotFound();

        TempData["Message"] = "Memory sharing has been disabled.";

        return RedirectToAction(nameof(Index));
    }

    // Public page for viewing a shared memory
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Shared(Guid shareToken)
    {
        if (shareToken == Guid.Empty)
            return NotFound();

        var memory = await _memoryRepository.GetSharedMemoryAsync(
            shareToken);

        if (memory == null)
            return NotFound();

        return View("SharedMemory", memory);
    }

    // AJAX Search and Category Filter
    [HttpGet]
    public async Task<IActionResult> SearchAjax(
        string? search, string? category)
    {
        string sessionKey = LastCategoryKey + UserId;

        if (string.IsNullOrWhiteSpace(category))
        {
            HttpContext.Session.Remove(sessionKey);
        }
        else
        {
            HttpContext.Session.SetString(sessionKey, category);
        }

        var memories = await _memoryRepository.GetByUserIdAsync(
            UserId, search, category);

        return PartialView("_MemoryList", memories);
    }

    // Display Create Memory Form
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadAlbums();

        var model = new Memory
        {
            MemoryDate = DateTime.Today
        };

        return View("~/Views/Memories/Create.cshtml", model);
    }

    // Save New Memory with Multiple Photos
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        Memory model, List<IFormFile>? photos)
    {
        ModelState.Remove("User");
        ModelState.Remove("UserId");
        ModelState.Remove("Album");

        ValidatePhotos(photos);

        if (model.AlbumId.HasValue)
        {
            var album = await _albumRepository.GetByIdAsync(
                model.AlbumId.Value, UserId);

            if (album == null)
            {
                ModelState.AddModelError(
                    "AlbumId",
                    "Please select a valid album.");
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadAlbums();

            return View("~/Views/Memories/Create.cshtml", model);
        }

        model.UserId = UserId;

        var uploadedPhotos = new List<MemoryPhoto>();

        if (photos != null)
        {
            foreach (var photo in photos.Where(p => p.Length > 0))
            {
                string imagePath = await SavePhoto(photo);

                uploadedPhotos.Add(new MemoryPhoto
                {
                    ImagePath = imagePath,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        if (uploadedPhotos.Count > 0)
        {
            model.ImagePath = uploadedPhotos[0].ImagePath;
        }

        int memoryId = await _memoryRepository.CreateAsync(model);

        if (uploadedPhotos.Count > 0)
        {
            await _memoryRepository.AddPhotosAsync(
                memoryId, UserId, uploadedPhotos);
        }

        _cache.Remove(CategoryCacheKey);

        await _hubContext.Clients.Group(UserId).SendAsync(
            "ReceiveNotification",
            "Your new memory '" + model.Title +
            "' was created successfully.");

        TempData["Message"] = "Memory created successfully.";

        return RedirectToAction(nameof(Index));
    }

    // Display one memory in read-only mode
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var item = await _memoryRepository.GetByIdAsync(id, UserId);

        if (item == null)
            return NotFound();

        item.Photos = (await _memoryRepository
            .GetPhotosByMemoryIdAsync(id, UserId)).ToList();

        return View("~/Views/Memories/Details.cshtml", item);
    }

    // Display Edit Memory Form
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await _memoryRepository.GetByIdAsync(id, UserId);

        if (item == null)
            return NotFound();

        await LoadAlbums();

        return View("~/Views/Memories/Edit.cshtml", item);
    }

    // Update Existing Memory, Remove Selected Photos and Add More Photos
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        Memory model,
        List<IFormFile>? photos,
        List<int>? deletedPhotoIds,
        bool removeLegacyImage = false)
    {
        if (id != model.Id)
            return BadRequest();

        var item = await _memoryRepository.GetByIdAsync(id, UserId);

        if (item == null)
            return NotFound();

        ModelState.Remove("User");
        ModelState.Remove("UserId");
        ModelState.Remove("Album");

        ValidatePhotos(photos);

        if (model.AlbumId.HasValue)
        {
            var album = await _albumRepository.GetByIdAsync(
                model.AlbumId.Value, UserId);

            if (album == null)
            {
                ModelState.AddModelError(
                    "AlbumId",
                    "Please select a valid album.");
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadAlbums();

            model.ImagePath = item.ImagePath;
            model.Photos = item.Photos;

            return View("~/Views/Memories/Edit.cshtml", model);
        }

        item.Title = model.Title;
        item.Story = model.Story;
        item.MemoryDate = model.MemoryDate;
        item.Category = model.Category;
        item.Place = model.Place;
        item.AlbumId = model.AlbumId;

        var removedPaths = new List<string>();

        // Delete selected saved photos after verifying ownership.
        if (deletedPhotoIds != null)
        {
            foreach (int photoId in deletedPhotoIds.Distinct())
            {
                var savedPhoto = item.Photos?
                    .FirstOrDefault(p => p.Id == photoId);

                if (savedPhoto == null)
                    continue;

                bool deleted = await _memoryRepository.DeletePhotoAsync(
                    photoId, id, UserId);

                if (deleted)
                {
                    removedPaths.Add(savedPhoto.ImagePath);
                }
            }
        }

        // Remove the old single-image path if requested.
        if (removeLegacyImage &&
            !string.IsNullOrWhiteSpace(item.ImagePath))
        {
            removedPaths.Add(item.ImagePath);
            item.ImagePath = null;
        }

        // If the main image was deleted, use another remaining photo.
        if (!string.IsNullOrWhiteSpace(item.ImagePath) &&
            removedPaths.Contains(item.ImagePath))
        {
            item.ImagePath = item.Photos?
                .Where(p =>
                    !removedPaths.Contains(p.ImagePath) &&
                    !(deletedPhotoIds?.Contains(p.Id) ?? false))
                .Select(p => p.ImagePath)
                .FirstOrDefault();
        }

        // Save newly uploaded photos to Azure Blob Storage.
        var uploadedPhotos = new List<MemoryPhoto>();

        if (photos != null)
        {
            foreach (var photo in photos.Where(p => p.Length > 0))
            {
                string imagePath = await SavePhoto(photo);

                uploadedPhotos.Add(new MemoryPhoto
                {
                    ImagePath = imagePath,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        // If no main image remains, use the first newly uploaded photo.
        if (string.IsNullOrWhiteSpace(item.ImagePath) &&
            uploadedPhotos.Count > 0)
        {
            item.ImagePath = uploadedPhotos[0].ImagePath;
        }

        await _memoryRepository.UpdateAsync(item);

        if (uploadedPhotos.Count > 0)
        {
            await _memoryRepository.AddPhotosAsync(
                id, UserId, uploadedPhotos);
        }

        // Delete photos from Azure after database updates succeed.
        foreach (var path in removedPaths.Distinct())
        {
            await DeletePhotoFileAsync(path);
        }

        TempData["Message"] = "Memory updated successfully.";

        return RedirectToAction(nameof(Index));
    }

    // Display Delete Confirmation
    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _memoryRepository.GetByIdAsync(id, UserId);

        return item == null
            ? NotFound()
            : View("Delete", item);
    }

    // Delete Memory
    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var item = await _memoryRepository.GetByIdAsync(id, UserId);

        if (item == null)
            return NotFound();

        var imagePaths = item.Photos?
            .Select(p => p.ImagePath)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList() ?? new List<string>();

        if (!string.IsNullOrWhiteSpace(item.ImagePath))
        {
            imagePaths.Add(item.ImagePath);
        }

        var result = await _memoryRepository.DeleteAsync(id, UserId);

        if (!result)
            return NotFound();

        foreach (var path in imagePaths.Distinct())
        {
            await DeletePhotoFileAsync(path);
        }

        _cache.Remove(CategoryCacheKey);

        TempData["Message"] = "Memory deleted successfully.";

        return RedirectToAction(nameof(Index));
    }

    // Validate multiple uploaded photos
    private void ValidatePhotos(List<IFormFile>? photos)
    {
        if (photos == null)
            return;

        foreach (var photo in photos)
        {
            if (photo.Length == 0)
                continue;

            var ext = Path.GetExtension(photo.FileName)
                .ToLowerInvariant();

            if (!AllowedPhotoExtensions.Contains(ext))
            {
                ModelState.AddModelError(
                    "photos",
                    "Only JPG, JPEG, PNG and WEBP images are allowed.");

                return;
            }

            if (photo.Length > MaxPhotoSize)
            {
                ModelState.AddModelError(
                    "photos",
                    "Each image must be 5 MB or smaller.");

                return;
            }
        }
    }

    // Save one uploaded photo to Azure Blob Storage
    private async Task<string> SavePhoto(IFormFile photo)
    {
        var ext = Path.GetExtension(photo.FileName).ToLowerInvariant();
        var name = $"{Guid.NewGuid()}{ext}";

        var blobClient = _blobContainer.GetBlobClient(name);

        var contentTypeProvider = new FileExtensionContentTypeProvider();

        if (!contentTypeProvider.TryGetContentType(name, out var contentType))
        {
            contentType = "application/octet-stream";
        }

        using var stream = photo.OpenReadStream();

        await blobClient.UploadAsync(
            stream,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = contentType
                }
            });

        return "/uploads/" + name;
    }

    // Delete a photo from Azure Blob Storage
    private async Task DeletePhotoFileAsync(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return;

        var fileName = Path.GetFileName(imagePath);

        if (string.IsNullOrWhiteSpace(fileName))
            return;

        await _blobContainer
            .GetBlobClient(fileName)
            .DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots);
    }
}
