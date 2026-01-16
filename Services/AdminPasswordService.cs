using Microsoft.AspNetCore.Identity;

namespace SlowDown.Services;

public class AdminPasswordService : IAdminPasswordService
{
    private readonly PasswordHasher<string> _hasher = new();
    private const string AdminUserId = "admin";

    public string Hash(string plainPassword)
        => _hasher.HashPassword(AdminUserId, plainPassword);

    public bool Verify(string hashedPassword, string plainPassword)
    {
        var result = _hasher.VerifyHashedPassword(AdminUserId, hashedPassword, plainPassword);
        return result == PasswordVerificationResult.Success
            || result == PasswordVerificationResult.SuccessRehashNeeded;
    }
}
