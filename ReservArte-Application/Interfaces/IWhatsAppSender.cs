namespace ReservArte.Application.Interfaces;

public sealed record WhatsAppMessage(string ToPhoneE164, string Text, string? TemplateName, IReadOnlyList<string> TemplateParameters);

public sealed record WhatsAppSendResult(bool Success, string? ExternalMessageId, string? Error);

public interface IWhatsAppSender
{
    string Provider { get; }

    Task<WhatsAppSendResult> SendAsync(Guid organizationId, WhatsAppMessage message, CancellationToken cancellationToken = default);
}
