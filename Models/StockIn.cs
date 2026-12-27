using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class StockIn
{
    public int Id { get; set; }

    public int SupplierId { get; set; }

    public DateTime StockInDate { get; set; }

    public decimal TotalAmount { get; set; }

    public DateTime CreateAt { get; set; }

    public int? CreateBy { get; set; }

    public DateTime? UpdateAt { get; set; }

    public int? UpdateBy { get; set; }

    public virtual ICollection<StockInDetail> StockInDetails { get; set; } = new List<StockInDetail>();

    public virtual Supplier Supplier { get; set; } = null!;
}
