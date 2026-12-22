using System.ComponentModel.DataAnnotations;

namespace Numaish.Models;

public class Category
{
    public int Id { get; set; }

    [Required]
    [StringLength(60)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public ICollection<Artwork> Artworks { get; set; } = new List<Artwork>();
}
