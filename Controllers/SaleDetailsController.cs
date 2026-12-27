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
    public class SaleDetailsController : ControllerBase
    {
        private readonly POSDbContext _context;

        public SaleDetailsController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/SaleDetails
        [HttpGet]
        public async Task<IActionResult> GetSaleDetails()
        {
            var details = await _context.SaleDetails
                .AsNoTracking()
                .Select(d => new
                {
                    d.Id,
                    d.SaleId,
                    d.ProductId,
                    ProductName = d.Product.Name,
                    d.Qty,
                    d.Price,
                    d.Total
                })
                .ToListAsync();

            return Ok(details);
        }

        // GET: api/SaleDetails/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetSaleDetail(int id)
        {
            var detail = await _context.SaleDetails
                .AsNoTracking()
                .Where(d => d.Id == id)
                .Select(d => new
                {
                    d.Id,
                    d.SaleId,
                    d.ProductId,
                    ProductName = d.Product.Name,
                    d.Qty,
                    d.Price,
                    d.Total
                })
                .FirstOrDefaultAsync();

            if (detail == null)
            {
                return NotFound(new
                {
                    message = "Sale detail not found."
                });
            }

            return Ok(detail);
        }

        // POST: api/SaleDetails
        [Authorize(Roles = "Admin,Cashier")]
        [HttpPost]
        public async Task<IActionResult> CreateSaleDetail(
            SaleDetailCreateRequest request)
        {
            if (request.SaleId <= 0 ||
                request.ProductId <= 0 ||
                request.Qty <= 0)
            {
                return BadRequest(new
                {
                    message = "Valid sale, product, and quantity are required."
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
                // Cashiers can only add details to their own sales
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

                if (await HasPaymentStarted(sale.Id))
                {
                    return Conflict(new
                    {
                        message = "Cannot modify a sale after payment has started."
                    });
                }

                var product = await _context.Products
                    .FirstOrDefaultAsync(p => p.Id == request.ProductId);

                if (product == null)
                {
                    return NotFound(new
                    {
                        message = "Product not found."
                    });
                }

                if (product.QtyInStock < request.Qty)
                {
                    return BadRequest(new
                    {
                        message = "Insufficient stock.",
                        availableStock = product.QtyInStock
                    });
                }

                decimal price = product.SellPrice;
                decimal total = price * request.Qty;

                var detail = new SaleDetail
                {
                    SaleId = sale.Id,
                    ProductId = product.Id,
                    Qty = request.Qty,
                    Price = price,
                    Total = total
                };

                // Deduct stock
                product.QtyInStock -= request.Qty;

                // Record stock movement
                var movement = new StockMovement
                {
                    ProductId = product.Id,
                    MovementType = "Sale",
                    QtyIn = 0,
                    QtyOut = request.Qty,
                    ReferenceId = sale.Id,
                    Note = "Products sold.",
                    CreateAt = DateTime.Now
                };

                _context.SaleDetails.Add(detail);
                _context.StockMovements.Add(movement);

                // Save the new detail and stock movement first
                await _context.SaveChangesAsync();

                // Recalculate sale total
                await UpdateSaleTotal(sale.Id);

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
                return CreatedAtAction(
                    nameof(GetSaleDetail),
                    new { id = detail.Id },
                    new
                    {
                        detail.Id,
                        detail.SaleId,
                        detail.ProductId,
                        ProductName = product.Name,
                        detail.Qty,
                        detail.Price,
                        detail.Total,
                        RemainingStock = product.QtyInStock
                    });
            }
            catch
            {
                await transaction.RollbackAsync();

                return StatusCode(500, new
                {
                    message = "An error occurred while adding the sale detail."
                });
            }
        }

        // PUT: api/SaleDetails/1
        [Authorize(Roles = "Admin,Manager")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateSaleDetail(
            int id,
            SaleDetailUpdateRequest request)
        {
            if (request.Qty <= 0)
            {
                return BadRequest(new
                {
                    message = "Quantity must be greater than zero."
                });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var detail = await _context.SaleDetails
                    .FirstOrDefaultAsync(d => d.Id == id);

                if (detail == null)
                {
                    return NotFound(new
                    {
                        message = "Sale detail not found."
                    });
                }

                if (await HasPaymentStarted(detail.SaleId))
                {
                    return Conflict(new
                    {
                        message = "Cannot modify a sale after payment has started."
                    });
                }

                var product = await _context.Products
                    .FirstOrDefaultAsync(p => p.Id == detail.ProductId);

                if (product == null)
                {
                    return NotFound(new
                    {
                        message = "Product not found."
                    });
                }

                int difference = request.Qty - detail.Qty;

                // Check stock if increasing quantity
                if (difference > 0 &&
                    product.QtyInStock < difference)
                {
                    return BadRequest(new
                    {
                        message = "Insufficient stock.",
                        availableStock = product.QtyInStock
                    });
                }

                // Adjust product stock
                product.QtyInStock -= difference;

                // Update sale detail
                detail.Qty = request.Qty;
                detail.Total = detail.Price * request.Qty;

                // Record stock adjustment
                var movement = new StockMovement
                {
                    ProductId = product.Id,
                    MovementType = "SaleAdjustment",
                    QtyIn = difference < 0 ? Math.Abs(difference) : 0,
                    QtyOut = difference > 0 ? difference : 0,
                    ReferenceId = detail.SaleId,
                    Note = "Sale quantity adjusted.",
                    CreateAt = DateTime.Now
                };

                _context.StockMovements.Add(movement);

                // Save the updated detail first
                await _context.SaveChangesAsync();

                // Recalculate using the updated database data
                await UpdateSaleTotal(detail.SaleId);

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Sale detail updated successfully.",
                    detail.Id,
                    detail.SaleId,
                    detail.ProductId,
                    detail.Qty,
                    detail.Price,
                    detail.Total,
                    RemainingStock = product.QtyInStock
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                return StatusCode(500, new
                {
                    message = "An error occurred while updating the sale detail.",
                    error = ex.InnerException?.InnerException?.Message
                            ?? ex.InnerException?.Message
                            ?? ex.Message
                });
            }
        }

        // DELETE: api/SaleDetails/1
        [Authorize(Roles = "Admin,Manager")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteSaleDetail(int id)
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var detail = await _context.SaleDetails
                    .FirstOrDefaultAsync(d => d.Id == id);

                if (detail == null)
                {
                    return NotFound(new
                    {
                        message = "Sale detail not found."
                    });
                }

                if (await HasPaymentStarted(detail.SaleId))
                {
                    return Conflict(new
                    {
                        message = "Cannot delete a sale detail after payment has started."
                    });
                }

                var product = await _context.Products
                    .FirstOrDefaultAsync(p => p.Id == detail.ProductId);

                if (product == null)
                {
                    return NotFound(new
                    {
                        message = "Product not found."
                    });
                }

                // Restore stock
                product.QtyInStock += detail.Qty;

                // Record stock reversal
                var movement = new StockMovement
                {
                    ProductId = product.Id,
                    MovementType = "SaleReversal",
                    QtyIn = detail.Qty,
                    QtyOut = 0,
                    ReferenceId = detail.SaleId,
                    Note = "Sale detail deleted; stock restored.",
                    CreateAt = DateTime.Now
                };

                int saleId = detail.SaleId;

                _context.StockMovements.Add(movement);
                _context.SaleDetails.Remove(detail);

                // Save the deletion first
                await _context.SaveChangesAsync();

                // Recalculate using the remaining details
                await UpdateSaleTotal(saleId);

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Sale detail deleted successfully.",
                    restoredStock = detail.Qty,
                    remainingStock = product.QtyInStock
                });
            }
            catch
            {
                await transaction.RollbackAsync();

                return StatusCode(500, new
                {
                    message = "An error occurred while deleting the sale detail."
                });
            }
        }

        // Check whether a successful or partial payment exists
        private async Task<bool> HasPaymentStarted(int saleId)
        {
            return await _context.Payments.AnyAsync(p =>
                p.SaleId == saleId &&
                (p.Status == "Paid" ||
                 p.Status == "PartiallyPaid"));
        }

        // Recalculate sale total
        private async Task UpdateSaleTotal(int saleId)
        {
            var sale = await _context.Sales
                .FirstOrDefaultAsync(s => s.Id == saleId);

            if (sale == null)
                return;

            sale.TotalAmount = await _context.SaleDetails
                .Where(d => d.SaleId == saleId)
                .SumAsync(d => (decimal?)d.Total) ?? 0;
        }
    }

    public class SaleDetailCreateRequest
    {
        public int SaleId { get; set; }

        public int ProductId { get; set; }

        public int Qty { get; set; }
    }

    public class SaleDetailUpdateRequest
    {
        public int Qty { get; set; }
    }
}