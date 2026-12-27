using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class StockMovement
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public string MovementType { get; set; } = null!;

    public int QtyIn { get; set; }

    public int QtyOut { get; set; }

    public int? ReferenceId { get; set; }

    public string? Note { get; set; }

    public DateTime CreateAt { get; set; }

    public int? CreateBy { get; set; }

    public virtual Product Product { get; set; } = null!;
}
