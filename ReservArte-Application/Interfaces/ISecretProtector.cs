namespace ReservArte.Application.Interfaces;

/// <summary>
/// Cifra y descifra secretos de un centro, como el token de acceso de Meta (H-62), para guardarlos
/// en la base sin que estén en claro.
/// </summary>
public interface ISecretProtector
{
    /// <summary>Texto cifrado (y autenticado) a partir del secreto en claro.</summary>
    string Protect(string plaintext);

    /// <summary>
    /// El secreto en claro. Lanza <see cref="System.Security.Cryptography.CryptographicException"/>
    /// si el texto está manipulado o se cifró con otras claves o con otro propósito.
    /// </summary>
    string Unprotect(string protectedText);
}
