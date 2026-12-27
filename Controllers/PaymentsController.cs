using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System_API.Data;
using POS_System_API.Models;

namespace POS_System_API.Controllers
{
    [Authorize(Roles = "Admin,Manager,Cashier")]
    [ApiController]
    [Route("api/[controller]")]
    public class PaymentsController : ControllerBase
    {
        private readonly POSDbContext _context;

        public PaymentsController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/Payments
        [HttpGet]
        public async Task<IActionResult> GetPayments()
        {
            var payments = await _context.Payments
                .AsNoTracking()
                .Select(p => new
                {
                    p.Id,
                    p.SaleId,
                    p.PaymentMethod,
                    p.Amount,
                    p.PaymentDate,
                    p.Status
                })
                .ToListAsync();

            return Ok(payments);
        }

        // GET: api/Payments/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetPayment(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid payment ID."
                });
            }
            var payment = await _context.Payments
                .AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => new
                {
                    p.Id,
                    p.SaleId,
                    p.PaymentMethod,
                    p.Amount,
                    p.PaymentDate,
                    p.Status
                })
                .FirstOrDefaultAsync();

            if (payment == null)
            {
                return NotFound(new
                {
                    message = "Payment not found."
                });
            }

            return Ok(payment);
        }

        // GET: api/Payments/Sale/1
        [HttpGet("Sale/{saleId}")]
        public async Task<IActionResult> GetPaymentsBySale(int saleId)
        {
            if (saleId <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid sale ID."
                });
            }
            var saleExists = await _context.Sales
                .AnyAsync(s => s.Id == saleId);

            if (!saleExists)
            {
                return NotFound(new
                {
                    message = "Sale not found."
                });
            }

            var payments = await _context.Payments
                .AsNoTracking()
                .Where(p => p.SaleId == saleId)
                .Select(p => new
                {
                    p.Id,
                    p.SaleId,
                    p.PaymentMethod,
                    p.Amount,
                    p.PaymentDate,
                    p.Status
                })
                .ToListAsync();

            return Ok(payments);
        }

        // POST: api/Payments
        [HttpPost]
        [Authorize(Roles = "Admin,Cashier")]
        public async Task<IActionResult> CreatePayment(
            PaymentCreateRequest request)
        {
            var allowedMethods = new[] { "Cash", "QR", "Card" };

            if (request.SaleId <= 0 ||
                string.IsNullOrWhiteSpace(request.PaymentMethod) ||
                !allowedMethods.Contains(request.PaymentMethod.Trim(),
                    StringComparer.OrdinalIgnoreCase) ||
                request.Amount <= 0)
            {
                return BadRequest(new
                {
                    message = "Valid sale, payment method (Cash, QR, Card), and amount are required."
                });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var sale = await _context.Sales
                    .FirstOrDefaultAsync(s => s.Id == request.SaleId);

                if (sale == null)
                {
                    return NotFound(new
                    {
                        message = "Sale not found."
                    });
                }
                // Cashiers can only receive payment for their own sales
                if (User.IsInRole("Cashier"))
                {
                    var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                    if (!int.TryParse(userIdClaim, out int currentUserId))
                    {
                        return Unauthorized(new
                        {
                            message = "Invalid user token."
                        });
                    }

                    if (sale.UserId != currentUserId)
                    {
                        return Forbid();
                    }
                }

                if (sale.TotalAmount <= 0)
                {
                    return BadRequest(new
                    {
                        message = "Cannot pay for a sale without sale details."
                    });
                }

                // Calculate total successful payments
                decimal totalPaid = await _context.Payments
                    .Where(p =>
                        p.SaleId == sale.Id &&
                        p.Status == "Paid")
                    .SumAsync(p => (decimal?)p.Amount) ?? 0;

                decimal remainingBalance =
                    sale.TotalAmount - totalPaid;

                if (remainingBalance <= 0)
                {
                    return Conflict(new
                    {
                        message = "This sale has already been fully paid."
                    });
                }

                if (request.Amount > remainingBalance)
                {
                    return BadRequest(new
                    {
                        message = "Payment amount exceeds the remaining balance.",
                        remainingBalance
                    });
                }

                var payment = new Payment
                {
                    SaleId = sale.Id,
                    PaymentMethod = allowedMethods.First(m =>
    string.Equals(
        m,
        request.PaymentMethod.Trim(),
        StringComparison.OrdinalIgnoreCase)),
                    Amount = request.Amount,
                    PaymentDate = DateTime.Now,
                    Status = "Paid"
                };

                _context.Payments.Add(payment);

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                decimal newTotalPaid = totalPaid + request.Amount;
                decimal newRemainingBalance =
                    sale.TotalAmount - newTotalPaid;

                string paymentStatus =
                    newRemainingBalance == 0
                        ? "Paid"
                        : "PartiallyPaid";

                return CreatedAtAction(
                    nameof(GetPayment),
                    new { id = payment.Id },
                    new
                    {
                        message = "Payment created successfully.",
                        payment.Id,
                        payment.SaleId,
                        payment.PaymentMethod,
                        payment.Amount,
                        payment.PaymentDate,
                        payment.Status,
                        TotalSaleAmount = sale.TotalAmount,
                        TotalPaid = newTotalPaid,
                        RemainingBalance = newRemainingBalance,
                        SalePaymentStatus = paymentStatus
                    });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                return StatusCode(500, new
                {
                    message = "An error occurred while creating the payment."
                });
            }
        }
        // PUT: api/Payments/Cancel/1
        [HttpPut("Cancel/{id}")]
        [Authorize(Roles = "Admin,Manager")]
        public async Task<IActionResult> CancelPayment(int id)
        {
            // Validate payment ID
            if (id <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid payment ID."
                });
            }
            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var payment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.Id == id);

                if (payment == null)
                {
                    return NotFound(new
                    {
                        message = "Payment not found."
                    });
                }

                if (payment.Status is not ("Pending" or "Paid"))
                {
                    return BadRequest(new
                    {
                        message = "This payment cannot be cancelled."
                    });
                }

                payment.Status = "Cancelled";

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Payment cancelled successfully.",
                    payment.Id,
                    payment.SaleId,
                    payment.Amount,
                    payment.Status
                });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                return StatusCode(500, new
                {
                    message = "An error occurred while cancelling the payment."
                });
            }
        }
    }

    public class PaymentCreateRequest
    {
        public int SaleId { get; set; }

        public string PaymentMethod { get; set; } = string.Empty;

        public decimal Amount { get; set; }
    }
}
