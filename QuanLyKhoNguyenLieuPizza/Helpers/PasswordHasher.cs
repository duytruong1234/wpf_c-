using System;
using System.Security.Cryptography;
using System.Text;

namespace QuanLyKhoNguyenLieuPizza.Helpers;

/// <summary>
/// Băm và xác thực mật khẩu an toàn bằng PBKDF2-HMAC-SHA256 kèm salt ngẫu nhiên.
/// Hỗ trợ nâng cấp trong suốt cho các mật khẩu cũ lưu dạng bản rõ khi đăng nhập thành công.
/// </summary>
public static class PasswordHasher
{
    private const string Prefix = "PBKDF2";
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int DefaultIterations = 100_000;

    public static bool IsHashed(string? storedPassword) =>
        !string.IsNullOrEmpty(storedPassword) &&
        storedPassword.StartsWith(Prefix + "$", StringComparison.Ordinal);

    public static string Hash(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("Mật khẩu không được rỗng.", nameof(password));

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            DefaultIterations,
            HashAlgorithmName.SHA256,
            KeySize);

        return $"{Prefix}${DefaultIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string? storedPassword, out bool needsRehash)
    {
        needsRehash = false;
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedPassword))
            return false;

        if (!IsHashed(storedPassword))
        {
            // Tương thích ngược tài khoản cũ (plaintext) với so sánh thời gian hằng
            var a = Encoding.UTF8.GetBytes(password);
            var b = Encoding.UTF8.GetBytes(storedPassword);
            bool match = a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
            needsRehash = match;
            return match;
        }

        var parts = storedPassword.Split('$');
        if (parts.Length != 4 || !int.TryParse(parts[1], out int iterations) || iterations < 10_000)
            return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expectedHash = Convert.FromBase64String(parts[3]);
            var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            bool valid = CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
            needsRehash = valid && iterations < DefaultIterations;
            return valid;
        }
        catch
        {
            return false;
        }
    }
}
