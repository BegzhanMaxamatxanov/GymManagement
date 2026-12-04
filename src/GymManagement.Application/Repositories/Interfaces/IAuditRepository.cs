using GymManagementApi.Common;
using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IAuditRepository
{
    Task AddAsync(AuditEntry entry);
    Task<PagedList<AuditEntry>> GetPageAsync(PagedQuery page);
}
