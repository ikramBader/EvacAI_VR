using System;
using System.IO;

namespace EvacAI.Facade
{
    /// <summary>
    /// M6 ErrorMapper: turns exceptions thrown by the domain modules
    /// into the status and error codes of the Phase 2 contract.
    /// Unexpected exceptions are mapped to a generic 500 so internal
    /// details never reach the UI.
    /// </summary>
    public static class ErrorMapper
    {
        public static FacadeResult Map(Exception ex)
        {
            if (ex is UnauthorizedAccessException)
            {
                return FacadeResult.Fail(
                    FacadeStatus.Forbidden,
                    FacadeErrorCode.RoleNotPermitted,
                    "Permission denied.");
            }

            if (ex is FileNotFoundException ||
                ex is DirectoryNotFoundException)
            {
                return FacadeResult.Fail(
                    FacadeStatus.NotFound,
                    FacadeErrorCode.NotFound,
                    "Not found.");
            }

            // ArgumentException also covers ArgumentNull and
            // ArgumentOutOfRange.
            if (ex is InvalidDataException ||
                ex is ArgumentException)
            {
                return FacadeResult.Fail(
                    FacadeStatus.Invalid,
                    FacadeErrorCode.ValidationFailed,
                    ex.Message);
            }

            if (ex is InvalidOperationException)
            {
                return FacadeResult.Fail(
                    FacadeStatus.Conflict,
                    FacadeErrorCode.StateConflict,
                    ex.Message);
            }

            return FacadeResult.Fail(
                FacadeStatus.Internal,
                FacadeErrorCode.Internal,
                "Internal error.");
        }
    }
}
