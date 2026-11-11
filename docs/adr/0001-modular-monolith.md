# ADR 0001: Modular monolith with assembly definitions

**Status:** Accepted

**Context:** Single APK on Meta Quest, fully offline, small team. Microservices are not applicable; a flat codebase would erode boundaries.

**Decision:** One Unity project with one `.asmdef` per module (M1-M6) plus `Core`. M7 is a separate Python workspace coupled only through the CSV schema.

**Consequences:** Illegal dependencies fail at compile time; modules can be unit-tested independently; slightly more boilerplate.
