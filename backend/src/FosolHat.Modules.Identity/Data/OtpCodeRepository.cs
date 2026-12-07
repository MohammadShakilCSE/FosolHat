using FosolHat.Modules.Identity.Entities;
using FosolHat.Modules.Identity.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Modules.Identity.Data;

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

    public void Add(OtpCode otpCode)
    {
        _db.OtpCodes.Add(otpCode);
    }
}
