namespace ReservArte.Application.DTOs.Account;

/// <summary>
/// Resultado de la solicitud de supresión de datos de la cuenta del token
/// (<c>POST /api/v1/account/deletion-request</c>, 1an3ckthc96). La API no borra
/// ni da de baja nada: el centro recibe un email y durante el piloto lo tramita
/// a mano.
/// </summary>
public class AccountDeletionRequestResult
{
    /// <summary>Momento UTC en que se registró la solicitud (el JSON lo serializa con <c>Z</c>).</summary>
    public DateTime RequestedAt { get; init; }
}
