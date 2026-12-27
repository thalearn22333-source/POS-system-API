using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System_API.Data;
using POS_System_API.Models;

namespace POS_System_API.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private readonly POSDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher;

        public UsersController(POSDbContext context)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<User>();
        }

        // GET: api/Users
        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users
                .AsNoTracking()
                .OrderBy(u => u.Id)
                .Select(u => new
                {
                    u.Id,
                    u.UserName,
                    u.Gender,
                    u.Email,
                    u.Status,
                    u.CreateAt,
                    u.CreateBy,
                    u.UpdateAt,
                    u.UpdateBy
                })
                .ToListAsync();

            return Ok(users);
        }

        // GET: api/Users/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetUser(int id)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid user ID." });

            var user = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == id)
                .Select(u => new
                {
                    u.Id,
                    u.UserName,
                    u.Gender,
                    u.Email,
                    u.Status,
                    u.CreateAt,
                    u.CreateBy,
                    u.UpdateAt,
                    u.UpdateBy
                })
                .FirstOrDefaultAsync();

            if (user == null)
                return NotFound(new { message = "User not found." });

            return Ok(user);
        }

        // POST: api/Users
        [HttpPost]
        public async Task<IActionResult> CreateUser(CreateUserRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.UserName))
                return BadRequest(new { message = "Username is required." });

            if (string.IsNullOrWhiteSpace(request.Email))
                return BadRequest(new { message = "Email is required." });

            if (string.IsNullOrWhiteSpace(request.Password) ||
                request.Password.Length < 8)
            {
                return BadRequest(new
                {
                    message = "Password must contain at least 8 characters."
                });
            }

            var email = request.Email.Trim();

            var emailExists = await _context.Users
                .AnyAsync(u => u.Email.ToLower() == email.ToLower());

            if (emailExists)
                return Conflict(new { message = "Email already exists." });

            var user = new User
            {
                UserName = request.UserName.Trim(),
                Gender = request.Gender,
                Email = email,
                Status = request.Status,
                CreateAt = DateTime.Now
            };

            user.PasswordHash = _passwordHasher.HashPassword(
                user,
                request.Password
            );

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetUser),
                new { id = user.Id },
                new
                {
                    message = "User created successfully.",
                    user.Id,
                    user.UserName,
                    user.Gender,
                    user.Email,
                    user.Status,
                    user.CreateAt
                });
        }

        // PUT: api/Users/1
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUser(
            int id,
            UpdateUserRequest request)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid user ID." });

            if (string.IsNullOrWhiteSpace(request.UserName))
                return BadRequest(new { message = "Username is required." });

            if (string.IsNullOrWhiteSpace(request.Email))
                return BadRequest(new { message = "Email is required." });

            if (!string.IsNullOrEmpty(request.Password) &&
                request.Password.Length < 8)
            {
                return BadRequest(new
                {
                    message = "Password must contain at least 8 characters."
                });
            }

            var user = await _context.Users.FindAsync(id);

            if (user == null)
                return NotFound(new { message = "User not found." });

            var email = request.Email.Trim();

            var emailExists = await _context.Users
                .AnyAsync(u => u.Id != id &&
                    u.Email.ToLower() == email.ToLower());

            if (emailExists)
                return Conflict(new { message = "Email already exists." });

            user.UserName = request.UserName.Trim();
            user.Gender = request.Gender;
            user.Email = email;
            user.Status = request.Status;
            user.UpdateAt = DateTime.Now;

            if (!string.IsNullOrEmpty(request.Password))
            {
                user.PasswordHash = _passwordHasher.HashPassword(
                    user,
                    request.Password
                );
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "User updated successfully."
            });
        }

        // DELETE: api/Users/1
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid user ID." });

            var user = await _context.Users
                .Include(u => u.Sales)
                .Include(u => u.UserRoles)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
                return NotFound(new { message = "User not found." });
            if (user.Id == 1)
            {
                return Conflict(new
                {
                    message = "The primary Admin account cannot be deleted."
                });
            }

            if (user.Sales.Any())
                return Conflict(new
                {
                    message = "Cannot delete this user because the user has sales records."
                });

            if (user.UserRoles.Any())
                return Conflict(new
                {
                    message = "Cannot delete this user because the user has assigned roles."
                });

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "User deleted successfully."
            });
        }
    }

    public class CreateUserRequest
    {
        public string UserName { get; set; } = string.Empty;
        public string? Gender { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool Status { get; set; } = true;
    }

    public class UpdateUserRequest
    {
        public string UserName { get; set; } = string.Empty;
        public string? Gender { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? Password { get; set; }
        public bool Status { get; set; }
    }
}