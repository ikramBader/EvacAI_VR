# Architecture Overview

EvacAI VR is a **modular monolith**: one Unity app, one deployable APK, but strictly separated modules, each in its own assembly definition (`.asmdef`) so illegal dependencies fail at compile time.

```
            +-------------------+
            |  M5 Summary & UI  |
            +---------+---------+
                      | (IEvacAIFacade only)
            +---------v---------+
            |  M6 Service Facade|
            +--+----+----+----+-+
               |    |    |    |
          +----v-+ +v---+ +v--+ +v----+
          | M1   | | M2 | | M3| | M4  |
          | Sim  | |Scen| |Log| |Auth |
          +----+-+ +-+--+ +-+-+ +--+--+
               \      |     |     /
                +-----v-----v----+
                |   Core (shared)  |
                +------------------+

  M7 Offline Analytics (Python) <-- CSV files copied from the headset
```

## Rules
1. M1-M4 depend only on `EvacAI.Core`.
2. M5 depends only on the facade (M6) and Core.
3. M6 is the only place that wires modules together.
4. M7 is decoupled: it only reads the CSV schema in `docs/data-schema.md`.
