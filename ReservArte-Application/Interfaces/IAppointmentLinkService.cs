using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Appointments;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Servicio de los enlaces del email de recordatorio (RA-869d7f61y, H-54).
/// Sin sesión: quien presenta un token válido actúa sobre la cita del centro.
/// Ver un enlace no cambia nada; ejecutarlo lo gasta y cancela la cita como la
/// clienta o sella la asistencia. Todo rechazo da el mismo mensaje: el enlace
/// no debe revelar por qué no vale.
/// </summary>
public interface IAppointmentLinkService
{
    /// <summary>
    /// Los datos de la cita del enlace para mostrarlos, sin escribir nada:
    /// los antivirus del correo abren los enlaces al recibirlo.
    /// </summary>
    Task<Result<AppointmentLinkDto>> GetAsync(string token, CancellationToken ct = default);

    /// <summary>
    /// Ejecuta la acción del enlace (<c>confirm</c> o <c>cancel</c>) una sola vez
    /// y gasta el token.
    /// </summary>
    Task<Result<AppointmentLinkDto>> ExecuteAsync(string token, CancellationToken ct = default);
}
