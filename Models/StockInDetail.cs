using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class StockInDetail
{
    public int Id { get; set; }

    public int StockInId { get; set; }

    public int ProductId { get; set; }

    public int Qty { get; set; }

    public decimal Cost { get; set; }

    public decimal Total { get; set; }

    public virtual Product Product { get; set; } = null!;

    public virtual StockIn StockIn { get; set; } = null!;
}
