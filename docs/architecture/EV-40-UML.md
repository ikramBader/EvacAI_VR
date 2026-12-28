# EvacAI VR · EV-40 architecture

The Unity client runs a single floor with configurable scenarios. The offline Python package reads exported records. It has no control path back into a running trial.

## Class diagram

```mermaid
classDiagram
    class IScenarioReader {
        <<interface>>
        +ListScenarioIds()
        +LoadScenario()
    }
    class IScenarioRepository {
        <<interface>>
        +Create()
        +Configure()
    }
    class IAuthService {
        <<interface>>
    }
    class ISimulation {
        <<interface>>
    }
    class IEventLogger {
        <<interface>>
    }
    TrialView ..> TrialSceneSetup : builds scene feedback
    TrialView ..> TrialSummaryText : formats outcomes
    TrialView --> EvacAIFacade
    EvacAIFacade --> FacadeService : assembles
    FacadeService --> ActiveScenarioStore
    ActiveScenarioStore --> IScenarioReader : reads
    FacadeService --> IScenarioRepository : writes
    IScenarioReader <|-- IScenarioRepository
    IScenarioRepository <|.. ScenarioRepository
    FacadeService --> IAuthService
    IAuthService <|.. LocalAuthService
    FacadeService --> ISimulation
    ISimulation <|.. SimulationController
    FacadeService ..> IEventLogger : factory
    IEventLogger <|.. TrialLogger
    IEventLogger <|.. CsvEventLogger
    TrialLogger --> PositionSampler
```

## Sequence diagram for a trial

The UI calls the Unity facade, which delegates session operations to FacadeService. The diagram combines those two entry points to keep the handover visible.

```mermaid
sequenceDiagram
    actor R as Researcher
    actor G as Guest
    participant UI as TrialView
    participant F as Facade
    participant S as ActiveScenarioStore
    participant M as SimulationController
    participant L as TrialLogger
    R->>UI: Sign in and select a saved scenario
    UI->>F: Login and SelectScenario
    F->>S: Select with researcher permissions
    S-->>F: Validated scenario
    R->>UI: Log out
    UI->>F: Logout
    G->>UI: Start as guest
    UI->>F: StartSession
    F->>S: GetActiveScenario
    alt Missing or invalid scenario
        F-->>UI: Reject start
    else Valid selection
        F->>L: BeginSession
        F->>M: Run after subscribing to events
        loop During movement
            M-->>L: OnEvent
        end
        M-->>F: Exit reached or timeout
        F->>M: BuildSummary
        F->>L: EndSession
        UI->>F: GetLastSummary
        UI-->>G: Show outcome and save status
        G->>UI: Finish
        UI->>F: ClearSummary
    end
```

## Data model

```mermaid
classDiagram
    class Scenario {
        string scenarioId
        string[] enabledObstacles
        string informationCue
        int timeLimitSec
    }
    class SessionRecordData {
        string sessionId
        string scenarioId
        int scenarioRevision
        string timestamp
        string outcome
        string exitReached
        float completionTimeSec
        float shortestPathLengthM
        float actualPathLengthM
        float pathEfficiency
    }
    class RoutePointData {
        int t
        float x
        float y
        float z
    }
    Scenario "1" <-- "0..*" SessionRecordData : identifies scenario and revision
    SessionRecordData "1" *-- "0..*" RoutePointData : route
    SessionRecordRepository ..> SessionRecordData : reads
    ExportService ..> SessionRecordData : exports
```

The scenario link is logical. Each session keeps its scenario ID and revision. Analysis groups by both fields so edits do not mix different trials. Missing efficiency is represented by -1 in memory and null in JSON. Read-only files and integrity verification help detect changes but cannot stop a filesystem owner deleting data.

## SOLID and design patterns

| Principle | Implementation | Evidence and boundary |
|---|---|---|
| Single responsibility | TrialSceneSetup binds geometry and feedback. TrialSummaryText formats results. | TrialSummaryTextTests checks full and compact routes. TrialView still handles input and UI coordination. |
| Open/closed | FacadeService receives a logger factory. | New loggers can implement IEventLogger. Full trial analytics require the richer TrialLogger record format. |
| Liskov substitution | Selection consumes IScenarioReader. | ActiveScenarioStoreTests exercises the file implementation and a memory reader. This covers selection and authorization only. |
| Interface segregation | IScenarioReader exposes load and list. IScenarioRepository adds create and configure. | The selection store cannot issue writes through its contract. |
| Dependency inversion | FacadeService accepts repository, authorization, simulation and environment interfaces. | EvacAIFacade.BuildService chooses concrete implementations in Unity. |

Repository isolates JSON persistence. SessionRecordData and RoutePointData are data transfer objects. The facade coordinates authorization and trial execution. Simulation events follow the Observer pattern. On end, the service detaches handlers before finalizing the record.

## Desktop acceptance checklist

- First use in the editor should offer PIN setup. Never use test credentials for a real trial.
- A researcher can create, update and select a scenario. Invalid time limits should show an explanation. A saved change alone does not select a new scenario.
- The guest start control requires a selection and researcher logout. Check both an exit and a timeout.
- The desktop summary should show the full route once, with no controller prompt. Verify the summary is cleared before another guest starts.
- Confirm the guest cannot list or export past records. Sign in as researcher to verify exports.

See [the 48 requirements](../EV-40-verification.md) for remaining device checks.
