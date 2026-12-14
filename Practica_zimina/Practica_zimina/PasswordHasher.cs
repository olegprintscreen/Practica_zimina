using System;
using System.Text;
using System.Security.Cryptography;

namespace Practica_zimina


{
    /// <summary>
    /// Хеширование паролей (задание 02 УП.02).
    /// В базе данных пароль хранится только в виде SHA-256 хеша.
    /// </summary>
    public static class PasswordHasher
    {
        /// <summary>Возвращает SHA-256 хеш строки в виде шестнадцатеричного текста.</summary>
        public static string Hash(string text)
        {
            if (text == null) return "";

            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Проверяет, что введённый пароль соответствует сохранённому хешу.</summary>
        public static bool Verify(string password, string storedHash)
        {
            if (storedHash == null) return false;
            return string.Equals(Hash(password), storedHash.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// True, если значение в базе уже является хешем SHA-256
        /// (64 символа из 0-9 и a-f).
        /// </summary>
        public static bool IsHash(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string v = value.Trim();
            if (v.Length != 64) return false;

            foreach (char c in v)
            {
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return false;
            }
            return true;
        }
    }
}
