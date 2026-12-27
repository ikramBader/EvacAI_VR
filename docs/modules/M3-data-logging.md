# M3 data logging

EV-19 records the participant in the session CSV. Assign the XR camera
to EvacAIFacade.participant or use a camera tagged MainCamera. With no
target the existing simulation log still works, with a warning.

Bake a walkable NavMesh and register active BuildingExit objects with
BuildingController. At session start the facade measures the shortest
complete NavMesh path to an active exit, projected onto XZ in metres.
The baseline stays fixed for that session.

AgentMoved rows for actor participant carry JSON {t,x,y,z} at t=0 and
every whole elapsed second. Dropped frames use linear interpolation.
Actual distance includes every observed XZ segment and the final partial
second. The participant UserAction row at SessionEnd reports elapsed
simulation seconds, actual distance, baseline and shortest / actual.
A missing path uses -1 metres. Unavailable efficiency is null. Session
end includes a timeout or manual stop and does not imply a successful exit.
The CSV schema is unchanged. This feature does not write signed JSON records.

## Verification

Run PositionSamplerTests in EditMode. In PlayMode start a session with
an assigned target and baked NavMesh. Walk a detour, then stop between
seconds 3 and 4. Check Sessions under persistentDataPath for four
participant points (0 through 3), fractional duration and the final
metrics. Repeat without moving and check for null efficiency.
