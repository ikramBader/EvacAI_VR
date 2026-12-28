using System;
using System.IO;
using System.Globalization;
using EvacAI.Core;

namespace EvacAI.Auth
{
    /// <summary>
    /// M4: Offline PIN authentication and RBAC.
    /// </summary>
    public class LocalAuthService : IAuthService
    {
        private readonly PinVerifier _pinVerifier =
            new PinVerifier();

        private readonly LockoutPolicy _lockoutPolicy =
            new LockoutPolicy();

        private readonly AuthConfigStore _configStore;

        private readonly RoleContext _roleContext =
            new RoleContext();

        private readonly AuthorizationGuard _authorizationGuard;

        private AuthConfig _config;
        private bool _storageFault;

        public LocalAuthService()
    : this(new AuthConfigStore())
        {
        }

        internal LocalAuthService(AuthConfigStore configStore)
        {
            _configStore = configStore
                ?? throw new ArgumentNullException(
                    nameof(configStore));

            _authorizationGuard =
                new AuthorizationGuard(_roleContext);
        }

        public UserRole CurrentRole =>
            _roleContext.CurrentRole;

        public bool IsResearcherAuthenticated =>
            _roleContext.IsResearcherAuthenticated;

        public int LockoutRemainingSeconds
        {
            get
            {
                if (_storageFault)
                    return 0;

                try
                {
                    LoadConfig();

                    if (_config == null ||
                        !_lockoutPolicy.IsLocked())
                        return 0;

                    double remaining =
                        (_lockoutPolicy.LockUntil.Value -
                         DateTime.UtcNow).TotalSeconds;

                    return Math.Max(
                        0, (int)Math.Ceiling(remaining));
                }
                catch
                {
                    return 0;
                }
            }
        }

        private void LoadConfig()
        {
            _config = null;

            if (!_configStore.Exists())
                return;

            AuthConfig config = _configStore.Load();

            if (config.schemaVersion != "1.0" ||
                config.kdf != "PBKDF2-HMAC-SHA256" ||
                config.iterations <= 0)
            {
                throw new InvalidDataException(
                    "Invalid authentication configuration.");
            }

            byte[] salt =
                Convert.FromBase64String(config.salt);

            byte[] hash =
                Convert.FromBase64String(config.pinHash);

            if (salt.Length != 16 || hash.Length != 32)
            {
                throw new InvalidDataException(
                    "Invalid salt or hash size.");
            }

            DateTime? lockUntil = null;

            if (!string.IsNullOrEmpty(config.lockUntil))
            {
                lockUntil = DateTime.ParseExact(
                    config.lockUntil,
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind)
                    .ToUniversalTime();
            }

            _lockoutPolicy.Restore(
                config.failedAttempts,
                lockUntil);

            _config = config;
        }

        private void SaveConfig()
        {
            if (_config == null)
            {
                throw new InvalidOperationException(
                    "Authentication is not configured.");
            }

            _config.failedAttempts =
                _lockoutPolicy.FailedAttempts;

            _config.lockUntil =
                _lockoutPolicy.LockUntil.HasValue
                    ? _lockoutPolicy.LockUntil.Value.ToString(
                        "O", CultureInfo.InvariantCulture)
                    : null;

            try
            {
                _configStore.Save(_config);
            }
            catch
            {
                _storageFault = true;
                _roleContext.EnterGuestMode();
                throw;
            }
        }

        public static void SetupDevicePin(string value)
        {
            if(string.IsNullOrEmpty(value) || value.Length<6 || value.Length>12)
                throw new ArgumentException("Use 6 to 12 digits.");
            new LocalAuthService().InitializePin(value,600000);
        }

        internal void InitializePin(
            string pin, int iterations)
        {
            if (_storageFault || _configStore.Exists())
            {
                throw new InvalidOperationException(
                    "PIN initialization is unavailable.");
            }

            if (string.IsNullOrWhiteSpace(pin))
            {
                throw new ArgumentException(
                    "PIN cannot be empty.", nameof(pin));
            }

            foreach (char digit in pin)
            {
                if (digit < '0' || digit > '9')
                {
                    throw new ArgumentException(
                        "PIN must contain only digits.",
                        nameof(pin));
                }
            }

            if (iterations <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(iterations));
            }

            byte[] salt = _pinVerifier.GenerateSalt();

            byte[] hash = _pinVerifier.HashPin(
                pin, salt, iterations);

            _config = new AuthConfig
            {
                schemaVersion = "1.0",
                kdf = "PBKDF2-HMAC-SHA256",
                iterations = iterations,
                salt = Convert.ToBase64String(salt),
                pinHash = Convert.ToBase64String(hash),
                failedAttempts = 0,
                lockUntil = null
            };

            _roleContext.EnterGuestMode();
            _lockoutPolicy.Reset();

            SaveConfig();
        }

        public bool TryLoginWithPin(string pin)
        {
            _roleContext.EnterGuestMode();

            if (_storageFault)
                return false;

            try
            {
                LoadConfig();

                if (_config == null)
                    return false;

                if (_lockoutPolicy.IsLocked())
                    return false;

                byte[] salt =
                    Convert.FromBase64String(_config.salt);

                byte[] expectedHash =
                    Convert.FromBase64String(_config.pinHash);

                bool isValid =
                    !string.IsNullOrEmpty(pin) &&
                    _pinVerifier.VerifyPin(
                        pin,
                        salt,
                        _config.iterations,
                        expectedHash);

                if (!isValid)
                {
                    _lockoutPolicy.RegisterFailure();
                    SaveConfig();
                    return false;
                }

                _lockoutPolicy.Reset();
                SaveConfig();

                _roleContext.EnterResearcherMode();

                return true;
            }
            catch (Exception)
            {
                _roleContext.EnterGuestMode();
                return false;
            }
        }

        public void Logout()
        {
            _roleContext.EnterGuestMode();
        }

        public bool HasPermission(Permission permission)
        {
            return _authorizationGuard.IsAllowed(permission);
        }
    }
}
