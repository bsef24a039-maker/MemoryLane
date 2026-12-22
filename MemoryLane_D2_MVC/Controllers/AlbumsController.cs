using MemoryLane_D2_MVC.Interfaces;
using MemoryLane_D2_MVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MemoryLane_D2_MVC.Controllers;

[Authorize(Policy = "MemoryAccess")]
public class AlbumsController : Controller
{
    private readonly IAlbumRepository _albumRepository;

    public AlbumsController(IAlbumRepository albumRepository)
    {
        _albumRepository = albumRepository;
    }

    private string UserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Display all albums.
    public async Task<IActionResult> Index()
    {
        var albums = await _albumRepository.GetByUserIdAsync(UserId);

        return View(albums);
    }

    // Display one album and its memories.
    public async Task<IActionResult> Details(int id)
    {
        var album = await _albumRepository.GetByIdAsync(id, UserId);

        if (album == null)
        {
            return NotFound();
        }

        album.Memories = (await _albumRepository
            .GetMemoriesByAlbumIdAsync(id, UserId)).ToList();

        return View(album);
    }

    // Display existing memories that can be added to an album.
    [HttpGet]
    public async Task<IActionResult> AddExisting(int id)
    {
        var album = await _albumRepository.GetByIdAsync(id, UserId);

        if (album == null)
        {
            return NotFound();
        }

        var memories = await _albumRepository
            .GetAvailableMemoriesAsync(id, UserId);

        ViewBag.AlbumId = id;
        ViewBag.AlbumName = album.Name;

        return View(memories);
    }

    // Add selected existing memories to an album.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddExisting(
        int id, List<int>? selectedMemoryIds)
    {
        var album = await _albumRepository.GetByIdAsync(id, UserId);

        if (album == null)
        {
            return NotFound();
        }

        if (selectedMemoryIds == null || !selectedMemoryIds.Any())
        {
            TempData["Message"] = "Please select at least one memory.";

            return RedirectToAction(
                nameof(AddExisting),
                new { id });
        }

        int addedCount = await _albumRepository.AddMemoriesToAlbumAsync(
            id,
            UserId,
            selectedMemoryIds);

        if (addedCount > 0)
        {
            TempData["Message"] =
                $"{addedCount} memory/memories added to the album successfully.";
        }
        else
        {
            TempData["Message"] =
                "No memories were added. Please check your selection.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // Remove a memory from an album without deleting it.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMemory(
        int albumId, int memoryId)
    {
        var album = await _albumRepository.GetByIdAsync(albumId, UserId);

        if (album == null)
        {
            return NotFound();
        }

        var result = await _albumRepository.RemoveMemoryFromAlbumAsync(
            memoryId,
            albumId,
            UserId);

        if (result)
        {
            TempData["Message"] =
                "Memory removed from album successfully. Your memory and photos are safe.";
        }
        else
        {
            TempData["Message"] =
                "Memory could not be removed from this album.";
        }

        return RedirectToAction(nameof(Details), new { id = albumId });
    }

    // Display Create Form.
    public IActionResult Create()
    {
        return View();
    }

    // Create Album.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Album model)
    {
        ModelState.Remove("User");
        ModelState.Remove("UserId");

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        model.UserId = UserId;

        await _albumRepository.CreateAsync(model);

        TempData["Message"] = "Album created successfully.";

        return RedirectToAction(nameof(Index));
    }

    // Delete Album.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _albumRepository.DeleteAsync(id, UserId);

        if (!result)
        {
            return NotFound();
        }

        TempData["Message"] =
            "Album deleted. Its memories and photos have been preserved.";

        return RedirectToAction(nameof(Index));
    }
}