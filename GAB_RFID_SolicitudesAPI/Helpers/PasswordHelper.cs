using System.Security.Cryptography;

namespace GAB_RFID_SolicitudesAPI.Helpers;

/// <summary>
/// Helper para hashing y verificación de contraseñas usando PBKDF2.
/// Implementación segura con salt automático.
/// </summary>
public static class PasswordHelper
{
    // Configuración de PBKDF2
    private const int SaltSize = 16;      // 128 bits
    private const int KeySize = 32;       // 256 bits
    private const int Iterations = 100000; // Número de iteraciones PBKDF2

    /// <summary>
    /// Genera un hash seguro de la contraseña.
    /// El formato es: salt:hash (separados por :)
    /// </summary>
    /// <param name="password">Contraseña en texto plano</param>
    /// <returns>String con salt y hash en formato base64</returns>
    public static string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("La contraseña no puede ser nula o vacía", nameof(password));

        // Generar salt aleatorio
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);

        // Generar hash usando PBKDF2
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            HashAlgorithmName.SHA256,
            Iterations,
            KeySize);

        // Convertir a base64: salt:hash
        string saltBase64 = Convert.ToBase64String(salt);
        string hashBase64 = Convert.ToBase64String(hash);

        return $"{saltBase64}:{hashBase64}";
    }

    /// <summary>
    /// Verifica si una contraseña coincide con su hash.
    /// </summary>
    /// <param name="password">Contraseña en texto plano a verificar</param>
    /// <param name="hashedPassword">Hash previamente generado</param>
    /// <returns>true si la contraseña coincide, false en caso contrario</returns>
    public static bool VerifyPassword(string password, string hashedPassword)
    {
        if (string.IsNullOrEmpty(password))
            return false;

        if (string.IsNullOrEmpty(hashedPassword))
            return false;

        // Parsear el hash: salt:hash
        string[] parts = hashedPassword.Split(':');
        if (parts.Length != 2)
            return false;

        if (!Convert.TryFromBase64String(parts[0], out byte[] salt) ||
            !Convert.TryFromBase64String(parts[1], out byte[] storedHash))
        {
            return false;
        }

        // Generar hash con el salt extraído
        byte[] computedHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            HashAlgorithmName.SHA256,
            Iterations,
            KeySize);

        // Comparar constantemente para evitar timing attacks
        return CryptographicOperations.FixedTimeEquals(computedHash, storedHash);
    }

    /// <summary>
    /// Verifica si un hash necesita ser reforzado (actualizado).
    /// Útil cuando aumentamos las iteraciones de PBKDF2.
    /// </summary>
    /// <param name="hashedPassword">Hash actual</param>
    /// <returns>true si el hash necesita ser regenerado</returns>
    public static bool NeedsRehash(string hashedPassword)
    {
        // Para implementaciones futuras, cuando se actualicen las iteraciones
        return false;
    }
}
