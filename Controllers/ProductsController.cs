using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System_API.Data;
using POS_System_API.Models;

namespace POS_System_API.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly POSDbContext _context;

        public ProductsController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/Products
        [HttpGet]
        public async Task<IActionResult> GetProducts()
        {
            var products = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Barcode,
                    p.SellPrice,
                    p.QtyInStock,
                    p.Photo,
                    p.CategoryId,
                    CategoryName = p.Category.Name,
                    p.CreateAt,
                    p.UpdateAt
                })
                .ToListAsync();

            return Ok(products);
        }

        // GET: api/Products/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetProduct(int id)
        {
            var product = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => p.Id == id)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Barcode,
                    p.SellPrice,
                    p.QtyInStock,
                    p.Photo,
                    p.CategoryId,
                    CategoryName = p.Category.Name,
                    p.CreateAt,
                    p.UpdateAt
                })
                .FirstOrDefaultAsync();

            if (product == null)
            {
                return NotFound(new { message = "Product not found." });
            }

            return Ok(product);
        }

        // POST: api/Products
        [Authorize(Roles = "Admin,Manager,StockManager")]
        [HttpPost]
        public async Task<IActionResult> CreateProduct(ProductRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.Barcode))
            {
                return BadRequest(new
                {
                    message = "Product name and barcode are required."
                });
            }

            if (request.SellPrice < 0 || request.QtyInStock < 0)
            {
                return BadRequest(new
                {
                    message = "Price and stock quantity cannot be negative."
                });
            }

            bool barcodeExists = await _context.Products
                .AnyAsync(p => p.Barcode == request.Barcode.Trim());

            if (barcodeExists)
            {
                return Conflict(new { message = "Barcode already exists." });
            }

            bool categoryExists = await _context.Categories
                .AnyAsync(c => c.Id == request.CategoryId);

            if (!categoryExists)
            {
                return BadRequest(new { message = "Category does not exist." });
            }

            var product = new Product
            {
                Name = request.Name.Trim(),
                Barcode = request.Barcode.Trim(),
                SellPrice = request.SellPrice,
                QtyInStock = 0,
                Photo = request.Photo,
                CategoryId = request.CategoryId,
                CreateAt = DateTime.Now
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetProduct),
                new { id = product.Id },
                product
            );
        }

        // PUT: api/Products/1
        [Authorize(Roles = "Admin,Manager,StockManager")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateProduct(
            int id,
            ProductRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name) ||
                string.IsNullOrWhiteSpace(request.Barcode))
            {
                return BadRequest(new
                {
                    message = "Product name and barcode are required."
                });
            }

            if (request.SellPrice < 0)
            {
                return BadRequest(new
                {
                    message = "Price and stock quantity cannot be negative."
                });
            }

            var product = await _context.Products.FindAsync(id);

            if (product == null)
            {
                return NotFound(new { message = "Product not found." });
            }

            string barcode = request.Barcode.Trim();

            bool barcodeExists = await _context.Products
                .AnyAsync(p => p.Barcode == barcode && p.Id != id);

            if (barcodeExists)
            {
                return Conflict(new { message = "Barcode already exists." });
            }

            bool categoryExists = await _context.Categories
                .AnyAsync(c => c.Id == request.CategoryId);

            if (!categoryExists)
            {
                return BadRequest(new { message = "Category does not exist." });
            }

            product.Name = request.Name.Trim();
            product.Barcode = barcode;
            product.SellPrice = request.SellPrice;
            product.Photo = request.Photo;
            product.CategoryId = request.CategoryId;
            product.UpdateAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Product updated successfully."
            });
        }

        // DELETE: api/Products/1
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);

            if (product == null)
            {
                return NotFound(new { message = "Product not found." });
            }

            bool hasSales = await _context.SaleDetails
                .AnyAsync(s => s.ProductId == id);

            bool hasStockIns = await _context.StockInDetails
                .AnyAsync(s => s.ProductId == id);

            bool hasMovements = await _context.StockMovements
                .AnyAsync(s => s.ProductId == id);

            if (hasSales || hasStockIns || hasMovements)
            {
                return Conflict(new
                {
                    message = "Cannot delete this product because it has related sales or stock records."
                });
            }

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Product deleted successfully." });
        }
    }

    public class ProductRequest
    {
        public string Name { get; set; } = string.Empty;

        public string Barcode { get; set; } = string.Empty;

        public decimal SellPrice { get; set; }

        public int QtyInStock { get; set; }

        public string? Photo { get; set; }

        public int CategoryId { get; set; }
    }
}