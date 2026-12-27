using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class Customer
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Gender { get; set; }

    public string? Tel { get; set; }

    public string? Address { get; set; }

    public string? Email { get; set; }

    public DateTime CreateAt { get; set; }

    public int? CreateBy { get; set; }

    public DateTime? UpdateAt { get; set; }

    public int? UpdateBy { get; set; }

    public virtual ICollection<Sale> Sales { get; set; } = new List<Sale>();
}
