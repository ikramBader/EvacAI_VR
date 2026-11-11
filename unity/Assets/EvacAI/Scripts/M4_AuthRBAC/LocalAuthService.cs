using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using EvacAI.Core;

namespace EvacAI.Auth
{
    /// <summary>M4: offline local auth + role based access control. Replace seed users with a persisted store.</summary>
    public class LocalAuthService : IAuthService
    {
        private struct Record { public string Salt; public string Hash; public UserRole Role; }

        private readonly Dictionary<string, Record> _users = new Dictionary<string, Record>();
        private readonly Dictionary<UserRole, HashSet<Permission>> _policy = new Dictionary<UserRole, HashSet<Permission>>
        {
            { UserRole.Participant, new HashSet<Permission>{ Permission.RunSession } },
            { UserRole.Operator,    new HashSet<Permission>{ Permission.RunSession, Permission.LoadScenario, Permission.ViewSummary } },
            { UserRole.Researcher,  new HashSet<Permission>{ Permission.RunSession, Permission.LoadScenario, Permission.ViewSummary, Permission.ExportData } },
            { UserRole.Admin,       new HashSet<Permission>{ Permission.RunSession, Permission.LoadScenario, Permission.EditScenario, Permission.ViewSummary, Permission.ExportData, Permission.ManageUsers } },
        };

        public void AddUser(string username, string password, UserRole role)
        {
            var salt = System.Guid.NewGuid().ToString("N");
            _users[username] = new Record { Salt = salt, Hash = Hash(password, salt), Role = role };
        }

        public bool TryLogin(string username, string password, out UserRole role)
        {
            role = UserRole.Participant;
            if (!_users.TryGetValue(username, out var r)) return false;
            if (Hash(password, r.Salt) != r.Hash) return false;
            role = r.Role; return true;
        }

        public bool IsAllowed(UserRole role, Permission p) => _policy.TryGetValue(role, out var set) && set.Contains(p);

        private static string Hash(string pw, string salt)
        {
            using (var kdf = new Rfc2898DeriveBytes(pw, Encoding.UTF8.GetBytes(salt), 10000))
                return System.Convert.ToBase64String(kdf.GetBytes(32));
        }
    }
}
