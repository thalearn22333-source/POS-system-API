using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class Product
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Barcode { get; set; } = null!;

    public decimal SellPrice { get; set; }

    public int QtyInStock { get; set; }

    public string? Photo { get; set; }

    public int CategoryId { get; set; }

    public DateTime CreateAt { get; set; }

    public int? CreateBy { get; set; }

    public DateTime? UpdateAt { get; set; }

    public int? UpdateBy { get; set; }

    public virtual Category Category { get; set; } = null!;

    public virtual ICollection<SaleDetail> SaleDetails { get; set; } = new List<SaleDetail>();

    public virtual ICollection<StockInDetail> StockInDetails { get; set; } = new List<StockInDetail>();

    public virtual ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
}
