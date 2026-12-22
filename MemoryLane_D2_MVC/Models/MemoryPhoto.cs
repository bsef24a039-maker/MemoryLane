
using System.ComponentModel.DataAnnotations;

namespace MemoryLane_D2_MVC.Models
{
    public class MemoryPhoto
    {
        public int Id { get; set; }

        [Required]
        public int MemoryId { get; set; }

        [Required]
        public string ImagePath { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public Memory? Memory { get; set; }
    }
}
