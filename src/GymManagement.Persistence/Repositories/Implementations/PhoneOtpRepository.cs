using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class PhoneOtpRepository : IPhoneOtpRepository
{
    private readonly AppDbContext _context;

    public PhoneOtpRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<PhoneOtp?> GetByChallengeTokenAsync(string challengeToken)
    {
        return await _context.PhoneOtpCodes
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.ChallengeToken == challengeToken);
    }

    public async Task<PhoneOtp?> GetByChallengeTokenForUpdateAsync(string challengeToken)
    {
        if (_context.Database.IsRelational())
        {
            return await _context.PhoneOtpCodes
                .FromSqlInterpolated($"SELECT * FROM \"PhoneOtpCodes\" WHERE \"ChallengeToken\" = {challengeToken} FOR UPDATE")
                .FirstOrDefaultAsync();
        }

        return await _context.PhoneOtpCodes
            .FirstOrDefaultAsync(o => o.ChallengeToken == challengeToken);
    }

    public async Task<PhoneOtp?> GetLatestByEmailAsync(string normalizedEmail, OtpPurpose purpose)
    {
        return await _context.PhoneOtpCodes
            .AsNoTracking()
            .Where(o => o.TargetEmail == normalizedEmail && o.Purpose == purpose)
            .OrderByDescending(o => o.Id)
            .FirstOrDefaultAsync();
    }

    public async Task MarkPreviousUnusedByEmailAsUsedAsync(string normalizedEmail, OtpPurpose purpose)
    {
        var unused = await _context.PhoneOtpCodes
            .Where(o => o.TargetEmail == normalizedEmail && o.Purpose == purpose && !o.IsUsed)
            .ToListAsync();
        foreach (var row in unused)
        {
            row.IsUsed = true;
        }
    }

    public async Task AddAsync(PhoneOtp otp)
    {
        await _context.PhoneOtpCodes.AddAsync(otp);
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
