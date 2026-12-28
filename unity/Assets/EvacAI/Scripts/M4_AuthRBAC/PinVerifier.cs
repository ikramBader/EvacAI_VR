using System;
using System.Security.Cryptography;

namespace EvacAI.Auth
{
    public class PinVerifier
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public byte[] GenerateSalt()
        {
            byte[] salt = new byte[SaltSize];

            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            return salt;
        }

        public byte[] HashPin(
            string pin, byte[] salt, int iterations)
        {
            if (string.IsNullOrEmpty(pin))
                throw new ArgumentException(
                    "PIN cannot be empty.", nameof(pin));

            if (salt == null || salt.Length != SaltSize)
                throw new ArgumentException(
                    "Invalid salt.", nameof(salt));

            if (iterations <= 0)
                throw new ArgumentOutOfRangeException(
                    nameof(iterations));

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            // CNG and the managed provider consume the same UTF-8 bytes and settings.
            byte[] native = WindowsPinKdf.Derive(pin,salt,iterations,HashSize);
            if (native != null) return native;
#endif
            using (var kdf = new Rfc2898DeriveBytes(
                pin,
                salt,
                iterations,
                HashAlgorithmName.SHA256))
            {
                return kdf.GetBytes(HashSize);
            }
        }

        public bool VerifyPin(
            string pin,
            byte[] salt,
            int iterations,
            byte[] expectedHash)
        {
            if (string.IsNullOrEmpty(pin))
                return false;

            if (expectedHash == null ||
                expectedHash.Length != HashSize)
                return false;

            byte[] actualHash = HashPin(
                pin, salt, iterations);

            try
            {
                return CryptographicOperations.FixedTimeEquals(
                    actualHash, expectedHash);
            }
            finally
            {
                Array.Clear(
                    actualHash, 0, actualHash.Length);
            }
        }
    }
}
