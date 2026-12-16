using Microsoft.AspNetCore.DataProtection;
using ReservArte.Application.Interfaces;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// <see cref="ISecretProtector"/> con ASP.NET Core Data Protection (H-62). Las claves viven en la
/// tabla <c>DataProtectionKeys</c> y rotan solas; el propósito fijo aísla estos secretos de los
/// demás usos de Data Protection (cookies, tokens de Identity).
/// </summary>
public sealed class DataProtectionSecretProtector : ISecretProtector
{
    /// <summary>Propósito de los secretos de WhatsApp. Cambiarlo deja ilegibles los ya guardados.</summary>
    public const string Purpose = "ReservArte.WhatsApp.v1";

    private readonly IDataProtector _protector;

    public DataProtectionSecretProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector(Purpose);
    }

    public string Protect(string plaintext)
    {
        ArgumentException.ThrowIfNullOrEmpty(plaintext);
        return _protector.Protect(plaintext);
    }

    public string Unprotect(string protectedText)
    {
        ArgumentException.ThrowIfNullOrEmpty(protectedText);
        return _protector.Unprotect(protectedText);
    }
}
