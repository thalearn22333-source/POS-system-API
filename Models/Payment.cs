using System;
using System.Collections.Generic;

namespace POS_System_API.Models;

public partial class Payment
{
    public int Id { get; set; }

    public int SaleId { get; set; }

    public string PaymentMethod { get; set; } = null!;

    public decimal Amount { get; set; }

    public DateTime PaymentDate { get; set; }

    public string Status { get; set; } = null!;

    public virtual Sale Sale { get; set; } = null!;
}
