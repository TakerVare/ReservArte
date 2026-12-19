namespace ReservArte.Application.DTOs.Account;

/// <summary>
/// Cambio de la contraseña de la cuenta autenticada (1an3ckthc94). La cuenta
/// sale del token: la ruta no lleva ningún identificador.
/// </summary>
public class ChangeAccountPasswordRequest
{
    public string CurrentPassword { get; init; } = string.Empty;
    public string NewPassword { get; init; } = string.Empty;
}
