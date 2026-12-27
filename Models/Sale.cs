using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class Sale
{
    public int Id { get; set; }

    public int? CustomerId { get; set; }

    public int UserId { get; set; }

    public DateTime SaleDate { get; set; }

    public decimal TotalAmount { get; set; }

    public virtual Customer? Customer { get; set; }

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public virtual ICollection<SaleDetail> SaleDetails { get; set; } = new List<SaleDetail>();

    public virtual User User { get; set; } = null!;
}
