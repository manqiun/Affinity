using System.Security.Cryptography;
using System.Text;

namespace ChatApi.Application;

public sealed class AdminAuthorizationService
{
    private readonly IConfiguration _configuration;

    public AdminAuthorizationService(
        IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public bool IsAuthorized(HttpContext context)
    {
        string? expectedKey =
            _configuration["Admin:ApiKey"];

        if (string.IsNullOrWhiteSpace(expectedKey))
        {
            return false;
        }

        if (!context.Request.Headers.TryGetValue(
                "X-Admin-Key",
                out Microsoft.Extensions.Primitives.StringValues
                    values) ||
            values.Count != 1)
        {
            return false;
        }

        string providedKey = values.ToString();

        byte[] expected =
            Encoding.UTF8.GetBytes(expectedKey);

        byte[] provided =
            Encoding.UTF8.GetBytes(providedKey);

        return CryptographicOperations.FixedTimeEquals(
            expected,
            provided);
    }
}