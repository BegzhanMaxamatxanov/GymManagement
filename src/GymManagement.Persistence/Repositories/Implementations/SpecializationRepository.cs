using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class SpecializationRepository : ISpecializationRepository
{
    private readonly AppDbContext _context;

    public SpecializationRepository(AppDbContext context) => _context = context;

    public Task<List<Specialization>> GetAllAsync() =>
        _context.Specializations.AsNoTracking().OrderBy(s => s.Name).ToListAsync();

    public Task<Specialization?> GetByIdAsync(int id) => _context.Specializations.FirstOrDefaultAsync(s => s.Id == id);

    public Task<Specialization?> FindByNameAsync(string name)
    {
        var wanted = name.Trim().ToLower();
        return _context.Specializations.FirstOrDefaultAsync(s => s.Name.ToLower() == wanted);
    }

    public async Task AddAsync(Specialization specialization) => await _context.Specializations.AddAsync(specialization);

    public void Remove(Specialization specialization) => _context.Specializations.Remove(specialization);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
