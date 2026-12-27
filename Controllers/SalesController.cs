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
    public class SalesController : ControllerBase
    {
        private readonly POSDbContext _context;

        public SalesController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/Sales
        [HttpGet]
        public async Task<IActionResult> GetSales()
        {
            var sales = await _context.Sales
                .AsNoTracking()
                .Select(s => new
                {
                    s.Id,
                    s.CustomerId,
                    CustomerName = s.Customer != null
                        ? s.Customer.Name
                        : "Walk-in Customer",
                    s.UserId,
                    UserName = s.User.UserName,
                    s.SaleDate,
                    s.TotalAmount
                })
                .ToListAsync();

            return Ok(sales);
        }

        // GET: api/Sales/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetSale(int id)
        {
            var sale = await _context.Sales
                .AsNoTracking()
                .Where(s => s.Id == id)
                .Select(s => new
                {
                    s.Id,
                    s.CustomerId,
                    CustomerName = s.Customer != null
                        ? s.Customer.Name
                        : "Walk-in Customer",
                    s.UserId,
                    UserName = s.User.UserName,
                    s.SaleDate,
                    s.TotalAmount,
                    Details = s.SaleDetails.Select(d => new
                    {
                        d.Id,
                        d.ProductId,
                        ProductName = d.Product.Name,
                        d.Qty,
                        d.Price,
                        d.Total
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (sale == null)
            {
                return NotFound(new
                {
                    message = "Sale not found."
                });
            }

            return Ok(sale);
        }

        // POST: api/Sales
        [HttpPost]
        [Authorize(Roles = "Admin,Cashier")]
        public async Task<IActionResult> CreateSale(SaleRequest request)
        {
            // Get UserId from JWT token
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userIdClaim, out int userId))
            {
                return Unauthorized(new
                {
                    message = "Invalid user token."
                });
            }

            if (request.CustomerId.HasValue)
            {
                bool customerExists = await _context.Customers
                    .AnyAsync(c => c.Id == request.CustomerId.Value);

                if (!customerExists)
                {
                    return BadRequest(new
                    {
                        message = "Customer does not exist."
                    });
                }
            }

            bool userExists = await _context.Users
                .AnyAsync(u => u.Id == userId && u.Status);

            if (!userExists)
            {
                return Unauthorized(new
                {
                    message = "User account is invalid or inactive."
                });
            }

            var sale = new Sale
            {
                CustomerId = request.CustomerId,
                UserId = userId,
                SaleDate = DateTime.Now,
                TotalAmount = 0
            };

            _context.Sales.Add(sale);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetSale),
                new { id = sale.Id },
                new
                {
                    sale.Id,
                    sale.CustomerId,
                    sale.UserId,
                    sale.SaleDate,
                    sale.TotalAmount
                }
            );
        }
    }

    public class SaleRequest
    {
        public int? CustomerId { get; set; }
    }
}