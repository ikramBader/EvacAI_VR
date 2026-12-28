using System;
using EvacAI.Core;

namespace EvacAI.Auth
{
    public class RoleContext
    {
        public UserRole CurrentRole { get; private set; }
            = UserRole.Participant;

        public string ResearcherToken { get; private set; }

        public bool IsResearcherAuthenticated
        {
            get
            {
                return CurrentRole == UserRole.Researcher
                    && !string.IsNullOrEmpty(ResearcherToken);
            }
        }

        internal void EnterResearcherMode()
        {
            ResearcherToken = Guid.NewGuid().ToString("N");

            CurrentRole = UserRole.Researcher;
        }

        public void EnterGuestMode()
        {
            ResearcherToken = null;

            CurrentRole = UserRole.Participant;
        }
    }
}