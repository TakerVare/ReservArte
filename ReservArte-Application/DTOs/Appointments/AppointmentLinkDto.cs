namespace ReservArte.Application.DTOs.Appointments;

/// <summary>
/// DTO para los enlaces públicos de la cita (RA-869d7f61y).
/// Contiene la información necesaria para mostrar el enlace público de una cita.
/// </summary>
public sealed record AppointmentLinkDto(string Action, DateOnly AppointmentDate, TimeOnly StartTime, string ServiceName, string EmployeeName, string OrganizationName);
