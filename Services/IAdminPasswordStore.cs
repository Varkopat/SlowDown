public interface IAdminPasswordStore
{
    Task<string?> GetHashedPasswordAsync();
    Task SetHashedPasswordAsync(string hashedPassword);
}
