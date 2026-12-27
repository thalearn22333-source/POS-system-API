using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System_API.Data;
using POS_System_API.Models;

namespace POS_System_API.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("api/[controller]")]
    [ApiController]
    public class UserRolesController : ControllerBase
    {
        private readonly POSDbContext _context;

        public UserRolesController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/UserRoles
        [HttpGet]
        public async Task<IActionResult> GetUserRoles()
        {
            var userRoles = await _context.UserRoles
                .AsNoTracking()
                .OrderBy(ur => ur.Id)
                .Select(ur => new
                {
                    ur.Id,
                    ur.UserId,
                    UserName = ur.User.UserName,
                    ur.RoleId,
                    RoleName = ur.Role.RoleName,
                    ur.CreateAt,
                    ur.CreateBy,
                    ur.UpdateAt,
                    ur.UpdateBy
                })
                .ToListAsync();

            return Ok(userRoles);
        }

        // GET: api/UserRoles/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetUserRole(int id)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid user role ID." });

            var userRole = await _context.UserRoles
                .AsNoTracking()
                .Where(ur => ur.Id == id)
                .Select(ur => new
                {
                    ur.Id,
                    ur.UserId,
                    UserName = ur.User.UserName,
                    ur.RoleId,
                    RoleName = ur.Role.RoleName,
                    ur.CreateAt,
                    ur.CreateBy,
                    ur.UpdateAt,
                    ur.UpdateBy
                })
                .FirstOrDefaultAsync();

            if (userRole == null)
                return NotFound(new { message = "User role assignment not found." });

            return Ok(userRole);
        }

        // GET: api/UserRoles/User/1
        [HttpGet("User/{userId}")]
        public async Task<IActionResult> GetRolesByUser(int userId)
        {
            if (userId <= 0)
                return BadRequest(new { message = "Invalid user ID." });

            var userExists = await _context.Users
                .AnyAsync(u => u.Id == userId);

            if (!userExists)
                return NotFound(new { message = "User not found." });

            var roles = await _context.UserRoles
                .AsNoTracking()
                .Where(ur => ur.UserId == userId)
                .Select(ur => new
                {
                    ur.Id,
                    ur.UserId,
                    UserName = ur.User.UserName,
                    ur.RoleId,
                    RoleName = ur.Role.RoleName,
                    ur.CreateAt
                })
                .ToListAsync();

            return Ok(roles);
        }

        // POST: api/UserRoles
        [HttpPost]
        public async Task<IActionResult> AssignRole(UserRoleRequest request)
        {
            if (request.UserId <= 0 || request.RoleId <= 0)
                return BadRequest(new { message = "Invalid user ID or role ID." });

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == request.UserId);

            if (user == null)
                return NotFound(new { message = "User not found." });

            var role = await _context.Roles
                .FirstOrDefaultAsync(r => r.Id == request.RoleId);

            if (role == null)
                return NotFound(new { message = "Role not found." });

            if (!role.Status)
                return BadRequest(new { message = "This role is inactive." });

            var alreadyAssigned = await _context.UserRoles
                .AnyAsync(ur =>
                    ur.UserId == request.UserId &&
                    ur.RoleId == request.RoleId);

            if (alreadyAssigned)
                return Conflict(new
                {
                    message = "This role is already assigned to the user."
                });

            var userRole = new UserRole
            {
                UserId = request.UserId,
                RoleId = request.RoleId,
                CreateAt = DateTime.Now
            };

            _context.UserRoles.Add(userRole);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetUserRole),
                new { id = userRole.Id },
                new
                {
                    message = "Role assigned successfully.",
                    userRole.Id,
                    userRole.UserId,
                    UserName = user.UserName,
                    userRole.RoleId,
                    RoleName = role.RoleName,
                    userRole.CreateAt
                });
        }

        // PUT: api/UserRoles/1
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUserRole(
            int id,
            UserRoleRequest request)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid user role ID." });

            if (request.UserId <= 0 || request.RoleId <= 0)
                return BadRequest(new { message = "Invalid user ID or role ID." });

            var userRole = await _context.UserRoles
                .FirstOrDefaultAsync(ur => ur.Id == id);

            if (userRole == null)
                return NotFound(new { message = "User role assignment not found." });

            var userExists = await _context.Users
                .AnyAsync(u => u.Id == request.UserId);

            if (!userExists)
                return NotFound(new { message = "User not found." });

            var role = await _context.Roles
                .FirstOrDefaultAsync(r => r.Id == request.RoleId);

            if (role == null)
                return NotFound(new { message = "Role not found." });

            if (!role.Status)
                return BadRequest(new { message = "This role is inactive." });

            var duplicate = await _context.UserRoles
                .AnyAsync(ur =>
                    ur.Id != id &&
                    ur.UserId == request.UserId &&
                    ur.RoleId == request.RoleId);

            if (duplicate)
                return Conflict(new
                {
                    message = "This role is already assigned to the user."
                });

            userRole.UserId = request.UserId;
            userRole.RoleId = request.RoleId;
            userRole.UpdateAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "User role updated successfully."
            });
        }

        // DELETE: api/UserRoles/1
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUserRole(int id)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid user role ID." });

            var userRole = await _context.UserRoles
                .FirstOrDefaultAsync(ur => ur.Id == id);

            if (userRole == null)
                return NotFound(new { message = "User role assignment not found." });
            // Protect the primary Admin account
            if (userRole.UserId == 1 && userRole.RoleId == 1)
            {
                return Conflict(new
                {
                    message = "Cannot remove the Admin role from the primary Admin account."
                });
            }
            _context.UserRoles.Remove(userRole);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "User role removed successfully."
            });
        }
    }

    public class UserRoleRequest
    {
        public int UserId { get; set; }
        public int RoleId { get; set; }
    }
}