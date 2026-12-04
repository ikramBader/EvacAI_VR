using EvacAI.Core;

namespace EvacAI.Auth
{
    public class AuthorizationGuard
    {
        private readonly RoleContext _roleContext;

        public AuthorizationGuard(RoleContext roleContext)
        {
            _roleContext = roleContext
                ?? throw new System.ArgumentNullException(
                    nameof(roleContext));
        }

        public bool IsAllowed(Permission permission)
        {
            switch (permission)
            {
                case Permission.RunSession:
                case Permission.ViewSummary:
                    return true;

                case Permission.LoadScenario:
                case Permission.EditScenario:
                case Permission.ExportData:
                    return _roleContext
                        .IsResearcherAuthenticated;

                default:
                    return false;
            }
        }
    }
}