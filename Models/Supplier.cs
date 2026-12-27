using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class Supplier
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Tel { get; set; }

    public string? Address { get; set; }

    public DateTime CreateAt { get; set; }

    public int? CreateBy { get; set; }

    public DateTime? UpdateAt { get; set; }

    public int? UpdateBy { get; set; }

    public virtual ICollection<StockIn> StockIns { get; set; } = new List<StockIn>();
}
