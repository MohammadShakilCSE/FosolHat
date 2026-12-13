using FosolHat.Domain.Identity;
using FosolHat.Application.Identity.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Identity;

public class OtpCodeRepository : IOtpCodeRepository
{
    private readonly IdentityDbContext _db;

    public OtpCodeRepository(IdentityDbContext db)
    {
        _db = db;
    }

    public async Task<OtpCode?> GetLatestAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        return await _db.OtpCodes
            .Where(o => o.PhoneNumber == phoneNumber)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<int> CountCreatedSinceAsync(string phoneNumber, DateTimeOffset since, CancellationToken cancellationToken)
    {
        return await _db.OtpCodes.CountAsync(o => o.PhoneNumber == phoneNumber && o.CreatedAt >= since, cancellationToken);
    }

    public async Task<int> CountAllCreatedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        return await _db.OtpCodes.CountAsync(o => o.CreatedAt >= since, cancellationToken);
    }

    public async Task<int> DeleteCreatedBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken)
    {
        // One DELETE statement instead of loading thousands of rows; it runs at once, outside the unit of work.
        return await _db.OtpCodes
            .Where(o => o.CreatedAt < before)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(OtpCode otpCode)
    {
        _db.OtpCodes.Add(otpCode);
    }
}
