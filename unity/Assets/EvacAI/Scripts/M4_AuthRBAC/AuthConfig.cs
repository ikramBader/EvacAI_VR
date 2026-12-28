using System;

namespace EvacAI.Auth
{
    [Serializable]
    public class AuthConfig
    {
        public string schemaVersion = "1.0";

        public string kdf = "PBKDF2-HMAC-SHA256";

        public int iterations;

        public string salt;

        public string pinHash;

        public int failedAttempts;

        public string lockUntil;
    }
}