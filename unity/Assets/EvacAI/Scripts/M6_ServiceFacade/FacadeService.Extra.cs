using System;
using System.Collections.Generic;
using EvacAI.Core;

namespace EvacAI.Facade
{
    /// <summary>
    /// Optional. The environment can implement this to expose the
    /// exit IDs (FR-02) for GET /building.
    /// </summary>
    public interface IBuildingInfo
    {
        IReadOnlyCollection<string> ExitIds { get; }
    }

    public sealed class BuildingInfo
    {
        public IReadOnlyCollection<string> ExitIds { get; }
        public IReadOnlyCollection<string> ObstacleSlotIds { get; }

        public BuildingInfo(
            IReadOnlyCollection<string> exitIds,
            IReadOnlyCollection<string> obstacleSlotIds)
        {
            ExitIds = exitIds;
            ObstacleSlotIds = obstacleSlotIds;
        }
    }

    public sealed class SessionStatus
    {
        public string State { get; }
        public int ElapsedSec { get; }

        public SessionStatus(string state, int elapsedSec)
        {
            State = state;
            ElapsedSec = elapsedSec;
        }
    }

    public sealed partial class FacadeService
    {
        private DateTime _startedUtc;

        /// <summary>GET /building (Researcher only).</summary>
        public FacadeResult<BuildingInfo> GetBuilding()
        {
            FacadeResult denied = Require(Permission.EditScenario);
            if (denied != null)
                return Fail<BuildingInfo>(denied);

            try
            {
                IReadOnlyCollection<string> exits =
                    new List<string>();

                IBuildingInfo info = _environment as IBuildingInfo;
                if (info != null && info.ExitIds != null)
                    exits = info.ExitIds;

                return FacadeResult<BuildingInfo>.Success(
                    new BuildingInfo(
                        exits, _environment.ObstacleSlotIds));
            }
            catch (Exception ex)
            {
                return Fail<BuildingInfo>(ErrorMapper.Map(ex));
            }
        }

        /// <summary>GET /sessions/current (FR-17, FR-23).</summary>
        public FacadeResult<SessionStatus> GetCurrentSession()
        {
            FacadeResult denied = Require(Permission.RunSession);
            if (denied != null)
                return Fail<SessionStatus>(denied);

            if (_simulation.IsRunning)
            {
                int elapsed = (int)(DateTime.UtcNow - _startedUtc)
                    .TotalSeconds;

                return FacadeResult<SessionStatus>.Success(
                    new SessionStatus("In Progress", elapsed));
            }

            string state = _last == null ? "Not Started" : "Ended";
            return FacadeResult<SessionStatus>.Success(
                new SessionStatus(state, 0));
        }
    }
}
