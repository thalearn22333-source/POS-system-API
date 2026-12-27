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
    public class CustomersController : ControllerBase
    {
        private readonly POSDbContext _context;

        public CustomersController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/Customers
        [HttpGet]
        public async Task<IActionResult> GetCustomers()
        {
            var customers = await _context.Customers
                .AsNoTracking()
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.Gender,
                    c.Tel,
                    c.Address,
                    c.Email,
                    c.CreateAt,
                    c.UpdateAt
                })
                .ToListAsync();

            return Ok(customers);
        }

        // GET: api/Customers/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetCustomer(int id)
        {
            var customer = await _context.Customers
                .AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.Gender,
                    c.Tel,
                    c.Address,
                    c.Email,
                    c.CreateAt,
                    c.UpdateAt
                })
                .FirstOrDefaultAsync();

            if (customer == null)
            {
                return NotFound(new { message = "Customer not found." });
            }

            return Ok(customer);
        }

        // POST: api/Customers
        [Authorize(Roles = "Admin,Manager,Cashier")]
        [HttpPost]
        public async Task<IActionResult> CreateCustomer(CustomerRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new { message = "Customer name is required." });
            }

            var customer = new Customer
            {
                Name = request.Name.Trim(),
                Gender = request.Gender,
                Tel = request.Tel,
                Address = request.Address,
                Email = request.Email,
                CreateAt = DateTime.Now
            };

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetCustomer),
                new { id = customer.Id },
                customer
            );
        }

        // PUT: api/Customers/1
        [Authorize(Roles = "Admin,Manager")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateCustomer(
            int id,
            CustomerRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new { message = "Customer name is required." });
            }

            var customer = await _context.Customers.FindAsync(id);

            if (customer == null)
            {
                return NotFound(new { message = "Customer not found." });
            }

            customer.Name = request.Name.Trim();
            customer.Gender = request.Gender;
            customer.Tel = request.Tel;
            customer.Address = request.Address;
            customer.Email = request.Email;
            customer.UpdateAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Customer updated successfully."
            });
        }

        // DELETE: api/Customers/1
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCustomer(int id)
        {
            var customer = await _context.Customers.FindAsync(id);

            if (customer == null)
            {
                return NotFound(new { message = "Customer not found." });
            }

            bool hasSales = await _context.Sales
                .AnyAsync(s => s.CustomerId == id);

            if (hasSales)
            {
                return Conflict(new
                {
                    message = "Cannot delete this customer because the customer has sales records."
                });
            }

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Customer deleted successfully." });
        }
    }

    public class CustomerRequest
    {
        public string Name { get; set; } = string.Empty;

        public string? Gender { get; set; }

        public string? Tel { get; set; }

        public string? Address { get; set; }

        public string? Email { get; set; }
    }
}