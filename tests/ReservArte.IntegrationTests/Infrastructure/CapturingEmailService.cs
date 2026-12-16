using System.Collections.Concurrent;
using ReservArte.Application.Interfaces;

namespace ReservArte.IntegrationTests.Infrastructure;

/// <summary>
/// Sustituto de <see cref="IEmailService"/>: guarda los correos en memoria para
/// que los tests puedan comprobarlos y no deja ficheros en ./sent-emails/.
/// Con <see cref="FailFor"/>, los envíos a una dirección lanzan una excepción, para
/// probar el camino de error sin afectar a los demás tests (la API es compartida).
/// </summary>
public sealed class CapturingEmailService : IEmailService
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();
    private readonly ConcurrentDictionary<string, string> _failures = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<EmailMessage> Sent => _sent.ToArray();

    /// <summary>Los envíos a <paramref name="to"/> fallarán con <paramref name="error"/>.</summary>
    public void FailFor(string to, string error) => _failures[to] = error;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (_failures.TryGetValue(message.To, out var error))
        {
            throw new InvalidOperationException(error);
        }

        _sent.Enqueue(message);
        return Task.CompletedTask;
    }
}
