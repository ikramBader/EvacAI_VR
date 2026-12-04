using System;
using System.Collections.Generic;

namespace EvacAI.Core
{
    /// <summary>M1</summary>
    public interface ISimulation
    {
        event Action<LogEvent> OnEvent;
        bool IsRunning { get; }
        void Run(ScenarioData scenario);
        void Stop();
        SessionSummary BuildSummary();
    }

    /// <summary>M2</summary>
    public interface IScenarioProvider
    {
        IReadOnlyList<string> ListScenarioIds();
        ScenarioData Load(string scenarioId);
    }

    /// <summary>M3</summary>
    public interface IEventLogger : IDisposable
    {
        string BeginSession(string scenarioId, string userId);
        void Log(LogEvent e);
        void EndSession(SessionSummary summary);
    }

    /// <summary>M4</summary>
    public interface IAuthService
    {
        bool TryLoginWithPin(string pin);
        bool HasPermission(Permission permission);
        void Logout();

        UserRole CurrentRole { get; }
        bool IsResearcherAuthenticated { get; }
        int LockoutRemainingSeconds { get; }
    }

    /// <summary>M6 - the only entry point the UI (M5) may use.</summary>
    public interface IEvacAIFacade
    {
        bool LoginWithPin(string pin);
        void Logout();

        IReadOnlyList<string> GetScenarios();
        bool StartSession(string scenarioId);
        void StopSession();
        SessionSummary GetLastSummary();

        UserRole CurrentRole { get; }
        bool IsResearcherAuthenticated { get; }
        int LockoutRemainingSeconds { get; }
    }
}