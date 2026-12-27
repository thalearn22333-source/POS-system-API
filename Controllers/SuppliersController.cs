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
    public class SuppliersController : ControllerBase
    {
        private readonly POSDbContext _context;

        public SuppliersController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/Suppliers
        [HttpGet]
        public async Task<IActionResult> GetSuppliers()
        {
            var suppliers = await _context.Suppliers
                .AsNoTracking()
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Tel,
                    s.Address,
                    s.CreateAt,
                    s.UpdateAt
                })
                .ToListAsync();

            return Ok(suppliers);
        }

        // GET: api/Suppliers/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetSupplier(int id)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .Where(s => s.Id == id)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Tel,
                    s.Address,
                    s.CreateAt,
                    s.UpdateAt
                })
                .FirstOrDefaultAsync();

            if (supplier == null)
            {
                return NotFound(new { message = "Supplier not found." });
            }

            return Ok(supplier);
        }

        // POST: api/Suppliers
        [Authorize(Roles = "Admin,Manager,StockManager")]
        [HttpPost]
        public async Task<IActionResult> CreateSupplier(SupplierRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new { message = "Supplier name is required." });
            }

            var supplier = new Supplier
            {
                Name = request.Name.Trim(),
                Tel = request.Tel,
                Address = request.Address,
                CreateAt = DateTime.Now
            };

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetSupplier),
                new { id = supplier.Id },
                supplier
            );
        }

        // PUT: api/Suppliers/1
        [Authorize(Roles = "Admin,Manager,StockManager")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateSupplier(
            int id,
            SupplierRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new { message = "Supplier name is required." });
            }

            var supplier = await _context.Suppliers.FindAsync(id);

            if (supplier == null)
            {
                return NotFound(new { message = "Supplier not found." });
            }

            supplier.Name = request.Name.Trim();
            supplier.Tel = request.Tel;
            supplier.Address = request.Address;
            supplier.UpdateAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Supplier updated successfully."
            });
        }

        // DELETE: api/Suppliers/1
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteSupplier(int id)
        {
            var supplier = await _context.Suppliers.FindAsync(id);

            if (supplier == null)
            {
                return NotFound(new { message = "Supplier not found." });
            }

            bool hasStockIns = await _context.StockIns
                .AnyAsync(s => s.SupplierId == id);

            if (hasStockIns)
            {
                return Conflict(new
                {
                    message = "Cannot delete this supplier because stock-in records are using it."
                });
            }

            _context.Suppliers.Remove(supplier);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Supplier deleted successfully." });
        }
    }

    public class SupplierRequest
    {
        public string Name { get; set; } = string.Empty;

        public string? Tel { get; set; }

        public string? Address { get; set; }
    }
}