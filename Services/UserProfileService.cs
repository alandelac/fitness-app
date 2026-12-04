using FitnessApp.Data;
using FitnessApp.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Services;

public class UserProfileService(FitnessDbContext db)
{
    public async Task<string?> GetNameAsync(CancellationToken cancellationToken = default)
    {
        var name = await db.UserProfiles
            .AsNoTracking()
            .OrderBy(profile => profile.Id)
            .Select(profile => profile.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
    }

    public async Task SaveNameAsync(string? name, CancellationToken cancellationToken = default)
    {
        var trimmed = name?.Trim();
        var normalized = string.IsNullOrEmpty(trimmed) ? null : trimmed;

        var profile = await db.UserProfiles
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            if (normalized is null)
            {
                return;
            }

            db.UserProfiles.Add(new UserProfile { Name = normalized });
        }
        else
        {
            profile.Name = normalized;
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
