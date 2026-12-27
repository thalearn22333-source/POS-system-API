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
    public class StockInsController : ControllerBase
    {
        private readonly POSDbContext _context;

        public StockInsController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/StockIns
        [HttpGet]
        public async Task<IActionResult> GetStockIns()
        {
            var stockIns = await _context.StockIns
                .AsNoTracking()
                .Include(s => s.Supplier)
                .Select(s => new
                {
                    s.Id,
                    s.SupplierId,
                    SupplierName = s.Supplier.Name,
                    s.StockInDate,
                    s.TotalAmount,
                    s.CreateAt,
                    s.UpdateAt
                })
                .ToListAsync();

            return Ok(stockIns);
        }

        // GET: api/StockIns/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetStockIn(int id)
        {
            var stockIn = await _context.StockIns
                .AsNoTracking()
                .Include(s => s.Supplier)
                .Where(s => s.Id == id)
                .Select(s => new
                {
                    s.Id,
                    s.SupplierId,
                    SupplierName = s.Supplier.Name,
                    s.StockInDate,
                    s.TotalAmount,
                    s.CreateAt,
                    s.UpdateAt
                })
                .FirstOrDefaultAsync();

            if (stockIn == null)
            {
                return NotFound(new { message = "Stock-in record not found." });
            }

            return Ok(stockIn);
        }

        // POST: api/StockIns
        [Authorize(Roles = "Admin,StockManager")]
        [HttpPost]
        public async Task<IActionResult> CreateStockIn(StockInRequest request)
        {
            if (request.TotalAmount < 0)
            {
                return BadRequest(new
                {
                    message = "Total amount cannot be negative."
                });
            }

            bool supplierExists = await _context.Suppliers
                .AnyAsync(s => s.Id == request.SupplierId);

            if (!supplierExists)
            {
                return BadRequest(new { message = "Supplier does not exist." });
            }

            var stockIn = new StockIn
            {
                SupplierId = request.SupplierId,
                StockInDate = request.StockInDate,
                TotalAmount = request.TotalAmount,
                CreateAt = DateTime.Now
            };

            _context.StockIns.Add(stockIn);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetStockIn),
                new { id = stockIn.Id },
                stockIn
            );
        }

        // PUT: api/StockIns/1
        [Authorize(Roles = "Admin,StockManager")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateStockIn(
            int id,
            StockInRequest request)
        {
            if (request.TotalAmount < 0)
            {
                return BadRequest(new
                {
                    message = "Total amount cannot be negative."
                });
            }

            var stockIn = await _context.StockIns.FindAsync(id);

            if (stockIn == null)
            {
                return NotFound(new { message = "Stock-in record not found." });
            }

            bool supplierExists = await _context.Suppliers
                .AnyAsync(s => s.Id == request.SupplierId);

            if (!supplierExists)
            {
                return BadRequest(new { message = "Supplier does not exist." });
            }

            stockIn.SupplierId = request.SupplierId;
            stockIn.StockInDate = request.StockInDate;
            stockIn.TotalAmount = request.TotalAmount;
            stockIn.UpdateAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Stock-in record updated successfully."
            });
        }

        // DELETE: api/StockIns/1
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteStockIn(int id)
        {
            var stockIn = await _context.StockIns
                .Include(s => s.StockInDetails)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (stockIn == null)
            {
                return NotFound(new { message = "Stock-in record not found." });
            }

            if (stockIn.StockInDetails.Any())
            {
                return Conflict(new
                {
                    message = "Cannot delete this stock-in record because it has stock-in details."
                });
            }

            _context.StockIns.Remove(stockIn);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Stock-in record deleted successfully."
            });
        }
    }

    public class StockInRequest
    {
        public int SupplierId { get; set; }

        public DateTime StockInDate { get; set; }

        public decimal TotalAmount { get; set; }
    }
}