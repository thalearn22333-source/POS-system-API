using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System_API.Data;
using POS_System_API.Models;

namespace POS_System_API.Controllers
{
    [Authorize(Roles = "Admin,Manager,StockManager")]
    [ApiController]
    [Route("api/[controller]")]
    public class StockInDetailsController : ControllerBase
    {
        private readonly POSDbContext _context;

        public StockInDetailsController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/StockInDetails
        [HttpGet]
        public async Task<IActionResult> GetStockInDetails()
        {
            var details = await _context.StockInDetails
                .AsNoTracking()
                .Select(d => new
                {
                    d.Id,
                    d.StockInId,
                    d.ProductId,
                    ProductName = d.Product.Name,
                    d.Qty,
                    d.Cost,
                    d.Total
                })
                .ToListAsync();

            return Ok(details);
        }

        // GET: api/StockInDetails/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetStockInDetail(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid stock-in detail ID."
                });
            }

            var detail = await _context.StockInDetails
                .AsNoTracking()
                .Where(d => d.Id == id)
                .Select(d => new
                {
                    d.Id,
                    d.StockInId,
                    d.ProductId,
                    ProductName = d.Product.Name,
                    d.Qty,
                    d.Cost,
                    d.Total
                })
                .FirstOrDefaultAsync();

            if (detail == null)
            {
                return NotFound(new
                {
                    message = "Stock-in detail not found."
                });
            }

            return Ok(detail);
        }

        // POST: api/StockInDetails
        [Authorize(Roles = "Admin,StockManager")]
        [HttpPost]
        public async Task<IActionResult> CreateStockInDetail(
            StockInDetailCreateRequest request)
        {
            if (request.StockInId <= 0 || request.ProductId <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid stock-in ID or product ID."
                });
            }

            if (request.Qty <= 0 || request.Cost < 0)
            {
                return BadRequest(new
                {
                    message = "Quantity must be greater than zero and cost cannot be negative."
                });
            }

            var stockIn = await _context.StockIns
                .FindAsync(request.StockInId);

            if (stockIn == null)
            {
                return BadRequest(new
                {
                    message = "Stock-in record does not exist."
                });
            }

            var product = await _context.Products
                .FindAsync(request.ProductId);

            if (product == null)
            {
                return BadRequest(new
                {
                    message = "Product does not exist."
                });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            decimal total = request.Qty * request.Cost;

            var detail = new StockInDetail
            {
                StockInId = request.StockInId,
                ProductId = request.ProductId,
                Qty = request.Qty,
                Cost = request.Cost,
                Total = total
            };

            product.QtyInStock += request.Qty;

            var movement = new StockMovement
            {
                ProductId = product.Id,
                MovementType = "StockIn",
                QtyIn = request.Qty,
                QtyOut = 0,
                ReferenceId = stockIn.Id,
                Note = "Stock received from supplier.",
                CreateAt = DateTime.Now
            };

            _context.StockInDetails.Add(detail);
            _context.StockMovements.Add(movement);

            stockIn.TotalAmount = await _context.StockInDetails
                .Where(d => d.StockInId == stockIn.Id)
                .SumAsync(d => d.Total) + total;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return CreatedAtAction(
                nameof(GetStockInDetail),
                new { id = detail.Id },
                new
                {
                    detail.Id,
                    detail.StockInId,
                    detail.ProductId,
                    ProductName = product.Name,
                    detail.Qty,
                    detail.Cost,
                    detail.Total
                }
            );
        }

        // PUT: api/StockInDetails/1
        [Authorize(Roles = "Admin,StockManager")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateStockInDetail(
            int id,
            StockInDetailUpdateRequest request)
        {
            if (id <= 0 || request.ProductId <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid stock-in detail ID or product ID."
                });
            }

            if (request.Qty <= 0 || request.Cost < 0)
            {
                return BadRequest(new
                {
                    message = "Quantity must be greater than zero and cost cannot be negative."
                });
            }

            var detail = await _context.StockInDetails
                .FindAsync(id);

            if (detail == null)
            {
                return NotFound(new
                {
                    message = "Stock-in detail not found."
                });
            }

            var newProduct = await _context.Products
                .FindAsync(request.ProductId);

            if (newProduct == null)
            {
                return BadRequest(new
                {
                    message = "Product does not exist."
                });
            }

            var oldProduct = await _context.Products
                .FindAsync(detail.ProductId);

            if (oldProduct == null)
            {
                return BadRequest(new
                {
                    message = "Original product does not exist."
                });
            }

            int oldQty = detail.Qty;

            // Check whether the old stock quantity can be reversed.
            int remainingStock = oldProduct.QtyInStock;

            if (oldProduct.Id == newProduct.Id)
            {
                remainingStock -= oldQty;

                if (remainingStock < 0)
                {
                    return Conflict(new
                    {
                        message = "Insufficient stock to reverse the original stock-in."
                    });
                }
            }
            else if (remainingStock < oldQty)
            {
                return Conflict(new
                {
                    message = "Insufficient stock to reverse the original stock-in."
                });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            // Reverse the original stock quantity.
            oldProduct.QtyInStock -= oldQty;

            // Add the updated stock quantity.
            newProduct.QtyInStock += request.Qty;

            // Update detail.
            detail.ProductId = request.ProductId;
            detail.Qty = request.Qty;
            detail.Cost = request.Cost;
            detail.Total = request.Qty * request.Cost;

            // Record stock movement.
            if (oldProduct.Id == newProduct.Id)
            {
                int difference = request.Qty - oldQty;

                if (difference > 0)
                {
                    _context.StockMovements.Add(new StockMovement
                    {
                        ProductId = newProduct.Id,
                        MovementType = "StockInAdjustment",
                        QtyIn = difference,
                        QtyOut = 0,
                        ReferenceId = detail.StockInId,
                        Note = "Stock-in quantity increased.",
                        CreateAt = DateTime.Now
                    });
                }
                else if (difference < 0)
                {
                    _context.StockMovements.Add(new StockMovement
                    {
                        ProductId = oldProduct.Id,
                        MovementType = "StockInAdjustment",
                        QtyIn = 0,
                        QtyOut = Math.Abs(difference),
                        ReferenceId = detail.StockInId,
                        Note = "Stock-in quantity decreased.",
                        CreateAt = DateTime.Now
                    });
                }
            }
            else
            {
                _context.StockMovements.Add(new StockMovement
                {
                    ProductId = oldProduct.Id,
                    MovementType = "StockInAdjustment",
                    QtyIn = 0,
                    QtyOut = oldQty,
                    ReferenceId = detail.StockInId,
                    Note = "Stock-in product changed.",
                    CreateAt = DateTime.Now
                });

                _context.StockMovements.Add(new StockMovement
                {
                    ProductId = newProduct.Id,
                    MovementType = "StockInAdjustment",
                    QtyIn = request.Qty,
                    QtyOut = 0,
                    ReferenceId = detail.StockInId,
                    Note = "New product added to stock-in.",
                    CreateAt = DateTime.Now
                });
            }

            // Recalculate stock-in total.
            var stockIn = await _context.StockIns
                .FindAsync(detail.StockInId);

            if (stockIn != null)
            {
                decimal otherDetailsTotal = await _context.StockInDetails
                    .Where(d => d.StockInId == detail.StockInId && d.Id != id)
                    .SumAsync(d => (decimal?)d.Total) ?? 0;

                stockIn.TotalAmount = otherDetailsTotal + detail.Total;
                stockIn.UpdateAt = DateTime.Now;
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return Ok(new
            {
                message = "Stock-in detail updated successfully."
            });
        }

        // DELETE: api/StockInDetails/1
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteStockInDetail(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid stock-in detail ID."
                });
            }

            var detail = await _context.StockInDetails
                .FindAsync(id);

            if (detail == null)
            {
                return NotFound(new
                {
                    message = "Stock-in detail not found."
                });
            }

            var product = await _context.Products
                .FindAsync(detail.ProductId);

            if (product == null)
            {
                return BadRequest(new
                {
                    message = "Product does not exist."
                });
            }

            if (product.QtyInStock < detail.Qty)
            {
                return Conflict(new
                {
                    message = "Cannot delete because some of this stock has already been used."
                });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            // Reverse stock quantity.
            product.QtyInStock -= detail.Qty;

            // Record stock movement.
            _context.StockMovements.Add(new StockMovement
            {
                ProductId = product.Id,
                MovementType = "StockInReversal",
                QtyIn = 0,
                QtyOut = detail.Qty,
                ReferenceId = detail.StockInId,
                Note = "Stock-in detail deleted.",
                CreateAt = DateTime.Now
            });

            var stockIn = await _context.StockIns
                .FindAsync(detail.StockInId);

            _context.StockInDetails.Remove(detail);

            if (stockIn != null)
            {
                decimal remainingTotal = await _context.StockInDetails
                    .Where(d => d.StockInId == detail.StockInId && d.Id != id)
                    .SumAsync(d => (decimal?)d.Total) ?? 0;

                stockIn.TotalAmount = remainingTotal;
                stockIn.UpdateAt = DateTime.Now;
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return Ok(new
            {
                message = "Stock-in detail deleted successfully."
            });
        }
    }

    public class StockInDetailCreateRequest
    {
        public int StockInId { get; set; }

        public int ProductId { get; set; }

        public int Qty { get; set; }

        public decimal Cost { get; set; }
    }

    public class StockInDetailUpdateRequest
    {
        public int ProductId { get; set; }

        public int Qty { get; set; }

        public decimal Cost { get; set; }
    }
}