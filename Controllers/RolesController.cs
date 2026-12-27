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
    public class RolesController : ControllerBase
    {
        private readonly POSDbContext _context;

        public RolesController(POSDbContext context)
        {
            _context = context;
        }

        // GET: api/Roles
        [HttpGet]
        public async Task<IActionResult> GetRoles()
        {
            var roles = await _context.Roles
                .AsNoTracking()
                .OrderBy(r => r.Id)
                .Select(r => new
                {
                    r.Id,
                    r.RoleName,
                    r.Status,
                    r.CreateAt,
                    r.CreateBy,
                    r.UpdateAt,
                    r.UpdateBy
                })
                .ToListAsync();

            return Ok(roles);
        }

        // GET: api/Roles/1
        [HttpGet("{id}")]
        public async Task<IActionResult> GetRole(int id)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid role ID." });

            var role = await _context.Roles
                .AsNoTracking()
                .Where(r => r.Id == id)
                .Select(r => new
                {
                    r.Id,
                    r.RoleName,
                    r.Status,
                    r.CreateAt,
                    r.CreateBy,
                    r.UpdateAt,
                    r.UpdateBy
                })
                .FirstOrDefaultAsync();

            if (role == null)
                return NotFound(new { message = "Role not found." });

            return Ok(role);
        }

        // POST: api/Roles
        [HttpPost]
        public async Task<IActionResult> CreateRole(Role role)
        {
            if (string.IsNullOrWhiteSpace(role.RoleName))
                return BadRequest(new { message = "Role name is required." });

            var roleName = role.RoleName.Trim();

            var exists = await _context.Roles
                .AnyAsync(r => r.RoleName.ToLower() == roleName.ToLower());

            if (exists)
                return Conflict(new { message = "Role name already exists." });

            var newRole = new Role
            {
                RoleName = roleName,
                Status = role.Status,
                CreateAt = DateTime.Now
            };

            _context.Roles.Add(newRole);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetRole),
                new { id = newRole.Id },
                new
                {
                    message = "Role created successfully.",
                    newRole.Id,
                    newRole.RoleName,
                    newRole.Status,
                    newRole.CreateAt
                });
        }

        // PUT: api/Roles/1
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateRole(int id, Role role)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid role ID." });

            if (string.IsNullOrWhiteSpace(role.RoleName))
                return BadRequest(new { message = "Role name is required." });

            var existingRole = await _context.Roles.FindAsync(id);

            if (existingRole == null)
                return NotFound(new { message = "Role not found." });

            var roleName = role.RoleName.Trim();

            var duplicate = await _context.Roles
                .AnyAsync(r => r.Id != id &&
                               r.RoleName.ToLower() == roleName.ToLower());

            if (duplicate)
                return Conflict(new { message = "Role name already exists." });

            existingRole.RoleName = roleName;
            existingRole.Status = role.Status;
            existingRole.UpdateAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Role updated successfully."
            });
        }

        // DELETE: api/Roles/1
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRole(int id)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid role ID." });

            var role = await _context.Roles
                .Include(r => r.UserRoles)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (role == null)
                return NotFound(new { message = "Role not found." });

            if (role.UserRoles.Any())
                return Conflict(new
                {
                    message = "Cannot delete this role because it is assigned to users."
                });

            _context.Roles.Remove(role);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Role deleted successfully."
            });
        }
    }
}