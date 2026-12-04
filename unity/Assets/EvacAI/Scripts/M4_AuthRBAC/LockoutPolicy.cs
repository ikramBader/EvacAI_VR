using System;

namespace EvacAI.Auth
{
    public class LockoutPolicy
    {
        private const int MaxFailedAttempts = 5;
        private const int LockoutSeconds = 30;

        public int FailedAttempts { get; private set; }

        public DateTime? LockUntil { get; private set; }

        public bool IsLocked()
        {
            if (!LockUntil.HasValue)
                return false;

            if (DateTime.UtcNow < LockUntil.Value)
                return true;

            Reset();

            return false;
        }

        public void RegisterFailure()
        {
            if (IsLocked())
                return;

            FailedAttempts++;

            if (FailedAttempts >= MaxFailedAttempts)
            {
                LockUntil = DateTime.UtcNow
                    .AddSeconds(LockoutSeconds);
            }
        }

        public void Restore(
            int failedAttempts,
            DateTime? lockUntil)
        {
            if (failedAttempts < 0 ||
                failedAttempts > MaxFailedAttempts)
            {
                throw new ArgumentException(
                    "Invalid failed attempts.");
            }

            if ((failedAttempts == MaxFailedAttempts)
                != lockUntil.HasValue)
            {
                throw new ArgumentException(
                    "Invalid lockout state.");
            }

            FailedAttempts = failedAttempts;
            LockUntil = lockUntil;

            IsLocked();
        }

        public void Reset()
        {
            FailedAttempts = 0;
            LockUntil = null;
        }
    }
}