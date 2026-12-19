namespace ReservArte.Application.DTOs.Account;

/// <summary>
/// Edición del perfil propio. El email no llega en el cuerpo: el email de
/// acceso no se cambia desde aquí (1an3ckthc93).
/// </summary>
public class UpdateAccountProfileRequest
{
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;

    /// <summary>Opcional; vacío o solo espacios deja el teléfono a null.</summary>
    public string? Phone { get; init; }
}
