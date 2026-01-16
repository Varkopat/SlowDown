using Azure.Identity;
using Azure.Security.KeyVault.Secrets;

namespace SlowDown.Services;

public class KeyVaultAdminPasswordStore : IAdminPasswordStore
{
    private readonly SecretClient _secretClient;
    private const string SecretName = "AdminPasswordHash";

    public KeyVaultAdminPasswordStore(IConfiguration config)
    {
        var vaultUrl =
            config["SlowDownVault"]  
            ?? throw new InvalidOperationException("Key Vault URL puuttuu (SlowDownVault).");

        _secretClient = new SecretClient(new Uri(vaultUrl), new DefaultAzureCredential());
    }

    public async Task<string?> GetHashedPasswordAsync()
    {
        try
        {
            var secret = await _secretClient.GetSecretAsync(SecretName);
            return secret.Value.Value;
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == 404)
        {
            return null; 
        }
    }

    public async Task SetHashedPasswordAsync(string hashedPassword)
    {
        await _secretClient.SetSecretAsync(SecretName, hashedPassword);
    }
}
