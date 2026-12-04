using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class EmailOtpRepository : IEmailOtpRepository
{
    private readonly AppDbContext _context;

    public EmailOtpRepository(AppDbContext context) => _context = context;

    public Task<EmailOtp?> GetByChallengeTokenAsync(string challengeToken) =>
        _context.EmailOtps.AsNoTracking().FirstOrDefaultAsync(o => o.ChallengeToken == challengeToken);

    public Task<EmailOtp?> GetByChallengeTokenForUpdateAsync(string challengeToken) =>
        _context.EmailOtps
            .FromSqlInterpolated($"SELECT * FROM \"EmailOtpCodes\" WHERE \"ChallengeToken\" = {challengeToken} FOR UPDATE")
            .FirstOrDefaultAsync();

    public Task<EmailOtp?> GetLatestByEmailAsync(string normalizedEmail, OtpPurpose purpose) =>
        _context.EmailOtps
            .AsNoTracking()
            .Where(o => o.TargetEmail == normalizedEmail && o.Purpose == purpose)
            .OrderByDescending(o => o.Id)
            .FirstOrDefaultAsync();

    public Task<int> CountIssuedSinceAsync(string normalizedEmail, OtpPurpose purpose, DateTime sinceUtc) =>
        _context.EmailOtps.CountAsync(o =>
            o.TargetEmail == normalizedEmail && o.Purpose == purpose && o.CreatedAt >= sinceUtc);

    public async Task MarkUnusedAsUsedAsync(string normalizedEmail, OtpPurpose purpose)
    {
        var unused = await _context.EmailOtps
            .Where(o => o.TargetEmail == normalizedEmail && o.Purpose == purpose && !o.IsUsed)
            .ToListAsync();
        unused.ForEach(o => o.IsUsed = true);
    }

    public async Task AddAsync(EmailOtp otp) => await _context.EmailOtps.AddAsync(otp);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
