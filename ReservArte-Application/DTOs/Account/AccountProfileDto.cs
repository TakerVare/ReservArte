namespace ReservArte.Application.DTOs.Account;

/// <summary>
/// Perfil propio que lee y edita la cuenta autenticada
/// (<c>GET|PUT /api/v1/account/profile</c>, 1an3ckthc93). La cuenta sale del
/// token, nunca de la ruta ni del cuerpo; el email no se cambia aquí.
/// </summary>
public class AccountProfileDto
{
    /// <summary>Id de la cuenta; también el de sus fichas de clienta y empleada, si las tiene.</summary>
    public int Id { get; init; }

    public string Email { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;

    /// <summary>Teléfono E.164; nulo si no consta.</summary>
    public string? Phone { get; init; }

    /// <summary>Valor de `Roles`.</summary>
    public string Rol { get; init; } = string.Empty;

    public bool TwoFactorEnabled { get; init; }

    /// <summary>Si la cuenta tiene contraseña fijada (cuentas de alta social, no).</summary>
    public bool HasPassword { get; init; }

    /// <summary>Si la cuenta tiene ficha <c>Customer</c> en el centro.</summary>
    public bool HasCustomerProfile { get; init; }
}
