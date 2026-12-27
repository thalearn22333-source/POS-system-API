using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System_API.Data;

namespace POS_System_API.Controllers
{
    [Authorize(Roles = "Admin,Manager,StockManager")]
    [Route("api/[controller]")]
    [ApiController]
    public class StockMovementsController : ControllerBase
    {
        private readonly POSDbContext _context;

        public StockMovementsController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/StockMovements

        [HttpGet]
        public async Task<IActionResult> GetStockMovements()
        {
            var movements = await _context.StockMovements
                .AsNoTracking()
                .OrderByDescending(sm => sm.CreateAt)
                .Select(sm => new
                {
                    sm.Id,
                    sm.ProductId,
                    ProductName = sm.Product.Name,
                    sm.MovementType,
                    sm.QtyIn,
                    sm.QtyOut,
                    sm.ReferenceId,
                    sm.Note,
                    sm.CreateAt,
                    sm.CreateBy
                })
                .ToListAsync();

            return Ok(movements);
        }

        // GET: api/StockMovements/5
        [HttpGet("{id}")]
        public async Task<IActionResult> GetStockMovement(int id)
        {
            if (id <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid stock movement ID."
                });
            }
            var movement = await _context.StockMovements
                .AsNoTracking()
                .Where(sm => sm.Id == id)
                .Select(sm => new
                {
                    sm.Id,
                    sm.ProductId,
                    ProductName = sm.Product.Name,
                    sm.MovementType,
                    sm.QtyIn,
                    sm.QtyOut,
                    sm.ReferenceId,
                    sm.Note,
                    sm.CreateAt,
                    sm.CreateBy
                })
                .FirstOrDefaultAsync();

            if (movement == null)
            {
                return NotFound(new { message = "Stock movement not found." });
            }

            return Ok(movement);
        }
        // GET: api/StockMovements/Product/1
        [HttpGet("Product/{productId}")]
        public async Task<IActionResult> GetStockMovementsByProduct(int productId)
        {
            if (productId <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid product ID."
                });
            }

            var productExists = await _context.Products
                .AnyAsync(p => p.Id == productId);

            if (!productExists)
            {
                return NotFound(new
                {
                    message = "Product not found."
                });
            }

            var movements = await _context.StockMovements
                .AsNoTracking()
                .Where(sm => sm.ProductId == productId)
                .OrderByDescending(sm => sm.CreateAt)
                .Select(sm => new
                {
                    sm.Id,
                    sm.ProductId,
                    ProductName = sm.Product.Name,
                    sm.MovementType,
                    sm.QtyIn,
                    sm.QtyOut,
                    sm.ReferenceId,
                    sm.Note,
                    sm.CreateAt,
                    sm.CreateBy
                })
                .ToListAsync();

            return Ok(movements);
        }
    }
}