using GymManagementApi.Common;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class AuditRepository : IAuditRepository
{
    private readonly AppDbContext _context;

    public AuditRepository(AppDbContext context) => _context = context;

    public async Task AddAsync(AuditEntry entry) => await _context.AuditEntries.AddAsync(entry);

    public Task<PagedList<AuditEntry>> GetPageAsync(PagedQuery page) =>
        _context.AuditEntries.AsNoTracking().OrderByDescending(a => a.Id).ToPagedListAsync(page);
}
