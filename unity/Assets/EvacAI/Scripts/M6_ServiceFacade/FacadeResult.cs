namespace EvacAI.Facade
{
    /// <summary>
    /// HTTP-like status codes from the Phase 2 service contract
    /// ("Error mapping"). The facade is called in-process, so these are
    /// plain enum values, not real HTTP responses.
    /// </summary>
    public enum FacadeStatus
    {
        Ok = 200,
        Created = 201,
        NoContent = 204,
        Malformed = 400,
        Unauthorized = 401,
        Forbidden = 403,
        MethodNotAllowed = 405,
        NotFound = 404,
        Conflict = 409,
        Invalid = 422,
        Locked = 423,
        Internal = 500
    }

    /// <summary>Machine-readable error codes (Phase 2, section 4.7).</summary>
    public enum FacadeErrorCode
    {
        None,
        MalformedRequest,
        InvalidPin,
        RoleNotPermitted,
        MethodNotAllowed,
        NotFound,
        StateConflict,
        NoActiveScenario,
        SessionInProgress,
        ValidationFailed,
        PinLocked,
        ExportWriteFailed,
        Internal
    }

    /// <summary>Result of a facade call that returns no value.</summary>
    public class FacadeResult
    {
        public FacadeStatus Status { get; }

        public FacadeErrorCode Code { get; }

        public string Message { get; }

        /// <summary>Only set for PinLocked (423).</summary>
        public int RetryAfterSec { get; }

        public bool IsSuccess
        {
            get { return (int)Status < 400; }
        }

        protected FacadeResult(
            FacadeStatus status,
            FacadeErrorCode code,
            string message,
            int retryAfterSec)
        {
            Status = status;
            Code = code;
            Message = message;
            RetryAfterSec = retryAfterSec;
        }

        public static FacadeResult Ok()
        {
            return new FacadeResult(
                FacadeStatus.Ok,
                FacadeErrorCode.None,
                null,
                0);
        }

        public static FacadeResult NoContent()
        {
            return new FacadeResult(
                FacadeStatus.NoContent,
                FacadeErrorCode.None,
                null,
                0);
        }

        public static FacadeResult Fail(
            FacadeStatus status,
            FacadeErrorCode code,
            string message,
            int retryAfterSec = 0)
        {
            return new FacadeResult(
                status, code, message, retryAfterSec);
        }
    }

    /// <summary>Result of a facade call that returns a value.</summary>
    public sealed class FacadeResult<T> : FacadeResult
    {
        /// <summary>Default value when the call failed.</summary>
        public T Value { get; }

        private FacadeResult(
            T value,
            FacadeStatus status,
            FacadeErrorCode code,
            string message,
            int retryAfterSec)
            : base(status, code, message, retryAfterSec)
        {
            Value = value;
        }

        public static FacadeResult<T> Success(
            T value,
            FacadeStatus status = FacadeStatus.Ok)
        {
            return new FacadeResult<T>(
                value,
                status,
                FacadeErrorCode.None,
                null,
                0);
        }

        public static FacadeResult<T> Created(T value)
        {
            return Success(value, FacadeStatus.Created);
        }

        public static FacadeResult<T> Failed(FacadeResult failure)
        {
            return new FacadeResult<T>(
                default(T),
                failure.Status,
                failure.Code,
                failure.Message,
                failure.RetryAfterSec);
        }

        public static FacadeResult<T> Failed(
            FacadeStatus status,
            FacadeErrorCode code,
            string message,
            int retryAfterSec = 0)
        {
            return new FacadeResult<T>(
                default(T),
                status,
                code,
                message,
                retryAfterSec);
        }
    }
}
