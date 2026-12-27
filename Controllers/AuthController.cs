using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using POS_System_API.Data;
using POS_System_API.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace POS_System_API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly POSDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher;
        private readonly IConfiguration _configuration;

        public AuthController(
            POSDbContext context,
            IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
            _passwordHasher = new PasswordHasher<User>();
        }

        // POST: api/Auth/login
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new
                {
                    message = "Email and password are required."
                });
            }

            var email = request.Email.Trim();

            var user = await _context.Users
                .Include(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u =>
                    u.Email.ToLower() == email.ToLower());

            if (user == null || !user.Status)
            {
                return Unauthorized(new
                {
                    message = "Invalid email or password."
                });
            }

            var passwordResult = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                request.Password
            );

            if (passwordResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new
                {
                    message = "Invalid email or password."
                });
            }

            if (passwordResult == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(
                    user,
                    request.Password
                );

                await _context.SaveChangesAsync();
            }

            var activeRoles = user.UserRoles
                .Where(ur => ur.Role.Status)
                .Select(ur => ur.Role.RoleName)
                .Distinct()
                .ToList();

            if (!activeRoles.Any())
            {
                return Unauthorized(new
                {
                    message = "Your account has no active roles."
                });
            }

            var jwtSettings = _configuration.GetSection("Jwt");

            var key = jwtSettings["Key"];
            var issuer = jwtSettings["Issuer"];
            var audience = jwtSettings["Audience"];

            if (string.IsNullOrWhiteSpace(key) ||
                string.IsNullOrWhiteSpace(issuer) ||
                string.IsNullOrWhiteSpace(audience) ||
                key.Length < 32)
            {
                throw new InvalidOperationException(
                    "JWT configuration is invalid."
                );
            }

            var expiryMinutes = int.Parse(
                jwtSettings["ExpiryMinutes"] ?? "60"
            );

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(ClaimTypes.Email, user.Email)
            };

            foreach (var role in activeRoles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            var securityKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(key)
            );

            var credentials = new SigningCredentials(
                securityKey,
                SecurityAlgorithms.HmacSha256
            );

            // Calculate expiration time once
            var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: expiresAt,
                signingCredentials: credentials
            );

            var tokenString = new JwtSecurityTokenHandler()
                .WriteToken(token);

            return Ok(new
            {
                message = "Login successful.",
                token = tokenString,
                expiresAt = expiresAt,
                user = new
                {
                    user.Id,
                    user.UserName,
                    user.Email,
                    Roles = activeRoles
                }
            });
        }

        // POST: api/Auth/register
        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterRequest request)
        {
            // 1. Validate required fields
            if (string.IsNullOrWhiteSpace(request.UserName) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new
                {
                    message = "Name, email, and password are required."
                });
            }

            if (request.Password.Length < 8)
            {
                return BadRequest(new
                {
                    message = "Password must be at least 8 characters."
                });
            }

            var email = request.Email.Trim();

            // 2. Check duplicate email
            var existingUser = await _context.Users
                .AnyAsync(u => u.Email.ToLower() == email.ToLower());

            if (existingUser)
            {
                return Conflict(new
                {
                    message = "Email already exists."
                });
            }

            // 3. Find Customer role
            var customerRole = await _context.Roles
                .FirstOrDefaultAsync(r =>
                    r.RoleName == "Customer" && r.Status);

            if (customerRole == null)
            {
                return BadRequest(new
                {
                    message = "Customer role is not available."
                });
            }

            // 4. Create User
            var user = new User
            {
                UserName = request.UserName.Trim(),
                Gender = request.Gender,
                Email = email,
                Status = true,
                CreateAt = DateTime.Now
            };

            user.PasswordHash = _passwordHasher.HashPassword(
                user,
                request.Password
            );

            // 5. Create Customer record
            var customer = new Customer
            {
                Name = request.UserName.Trim(),
                Gender = request.Gender,
                Tel = request.Tel,
                Address = request.Address,
                Email = email,
                CreateAt = DateTime.Now
            };

            // 6. Assign Customer role automatically
            var userRole = new UserRole
            {
                User = user,
                RoleId = customerRole.Id,
                CreateAt = DateTime.Now
            };

            // 7. Save everything in one transaction
            using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                _context.Users.Add(user);
                _context.Customers.Add(customer);
                _context.UserRoles.Add(userRole);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return StatusCode(201, new
                {
                    message = "Customer registered successfully.",
                    userId = user.Id,
                    customerId = customer.Id,
                    user.UserName,
                    user.Email,
                    role = "Customer"
                });
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
    }

    public class LoginRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        public string UserName { get; set; } = string.Empty;
        public string? Gender { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? Tel { get; set; }
        public string? Address { get; set; }
    }
}