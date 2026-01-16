using Microsoft.AspNetCore.Identity;

namespace SlowDown.Services;

public interface IAdminPasswordService
{
    string Hash(string plainPassword);
    bool Verify(string hashedPassword, string plainPassword);
}
