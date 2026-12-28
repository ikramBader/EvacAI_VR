using System;
using System.Text;
using EvacAI.DataLogging;
using UnityEngine;

namespace EvacAI.Facade
{
    public sealed class RouterResponse
    {
        public FacadeStatus Status;
        public FacadeErrorCode Code;
        public string Message;
        public int RetryAfterSec;
        public string Allow;
        public string ETag;
        public object Data;

        public bool IsSuccess
        {
            get { return (int)Status < 400; }
        }

        /// <summary>Error body of the contract (section 4.7).</summary>
        public string ToErrorJson()
        {
            string details = RetryAfterSec > 0
                ? "{\"retryAfterSec\":" + RetryAfterSec + "}"
                : "{}";

            return "{\"error\":{\"code\":\"" + Router.CodeName(Code) +
                "\",\"message\":\"" + Escape(Message) +
                "\",\"details\":" + details + "}}";
        }

        private static string Escape(string s)
        {
            if (s == null)
                return "";

            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '"' || c == '\\')
                    sb.Append('\\');
                if (c >= ' ')
                    sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// M6 Router: in-process dispatch of the /api/v1 contract. No
    /// sockets. Role checks stay in FacadeService (RBAC guard).
    /// </summary>
    public static class Router
    {
        private const string Prefix = "/api/v1";

        [Serializable]
        private class PatchBody
        {
            public string[] enabledObstacles;
            public string informationCue;
            public int timeLimitSec = int.MinValue;
        }

        [Serializable]
        private class ExportBody
        {
            public string format;
            public string[] sessionIds;
        }

        [Serializable]
        private class PinBody
        {
            public string pin;
        }

        [Serializable]
        private class ScenarioIdBody
        {
            public string scenarioId;
        }

        public static RouterResponse Dispatch(
            FacadeService service,
            string method,
            string path,
            string body)
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            if (string.IsNullOrEmpty(method) ||
                string.IsNullOrEmpty(path))
            {
                return Error(
                    FacadeStatus.Malformed,
                    FacadeErrorCode.MalformedRequest,
                    "Method and path are required.");
            }

            method = method.ToUpperInvariant();

            int q = path.IndexOf('?');
            string query = q < 0 ? "" : path.Substring(q + 1);
            if (q >= 0)
                path = path.Substring(0, q);

            path = path.TrimEnd('/');

            if (!path.StartsWith(Prefix, StringComparison.Ordinal))
                return NotFound("Unknown path.");

            string route = path.Substring(Prefix.Length);

            try
            {
                switch (route)
                {
                    case "/auth/pin/verify":
                        if (method != "POST")
                            return NotAllowed("POST");
                        PinBody pin;
                        if (!TryParse(body, out pin))
                            return Malformed();
                        return Wrap(service.Login(pin.pin));

                    case "/auth/session":
                        if (method != "GET") return NotAllowed("GET");
                        return Wrap(FacadeResult<Core.UserRole>.Success(service.CurrentRole));

                    case "/auth/logout":
                        if (method != "POST")
                            return NotAllowed("POST");
                        return Wrap(service.Logout());

                    case "/building":
                        if (method != "GET")
                            return NotAllowed("GET");
                        return Wrap(service.GetBuilding());

                    case "/scenarios":
                        if (method == "GET")
                            return Wrap(service.ListScenarios());
                        if (method == "POST")
                        {
                            Core.Scenario sc;
                            if (!TryParse(body, out sc))
                                return Malformed();
                            return Wrap(service.CreateScenario(sc));
                        }
                        return NotAllowed("GET, POST");

                    case "/active-scenario":
                        if (method == "GET")
                            return Wrap(service.GetActiveScenario());
                        if (method == "PUT")
                        {
                            ScenarioIdBody sel;
                            if (!TryParse(body, out sel))
                                return Malformed();
                            return Wrap(
                                service.SelectScenario(
                                    sel.scenarioId));
                        }
                        return NotAllowed("GET, PUT");

                    case "/sessions":
                        if (method != "POST")
                            return NotAllowed("POST");
                        return Wrap(service.StartSession());

                    case "/sessions/current":
                        if (method != "GET")
                            return NotAllowed("GET");
                        return Wrap(service.GetCurrentSession());

                    case "/sessions/current/summary":
                        if (method != "GET")
                            return NotAllowed("GET");
                        return Wrap(service.GetLastSummary());

                    case "/session-records":
                        if (method != "GET")
                            return NotAllowed("GET");
                        return RecordPage(service, query);

                    case "/exports":
                        if (method != "GET" && method != "POST")
                            return NotAllowed("GET, POST");
                        if (method == "GET") return Wrap(service.ListExports());
                        ExportBody request;
                        if (!TryParse(body, out request)) return Malformed();
                        bool csv = string.Equals(request.format, "CSV", StringComparison.OrdinalIgnoreCase);
                        if (!csv && !string.Equals(request.format, "JSON", StringComparison.OrdinalIgnoreCase))
                            return Malformed();
                        return Wrap(service.ExportSessions(csv ? ExportFormat.Csv : ExportFormat.Json,
                            request.sessionIds));
                }

                if (route.StartsWith("/scenarios/", StringComparison.Ordinal))
                {
                    string id = route.Substring("/scenarios/".Length);
                    if (method == "GET") return Wrap(service.GetScenario(id));
                    if (method != "PATCH") return NotAllowed("GET, PATCH");
                    if (string.IsNullOrWhiteSpace(body)) return Malformed();
                    var patch = new PatchBody();
                    try { JsonUtility.FromJsonOverwrite(body, patch); }
                    catch (ArgumentException) { return Malformed(); }
                    int? seconds = patch.timeLimitSec == int.MinValue ? (int?)null : patch.timeLimitSec;
                    if (seconds == null && patch.enabledObstacles == null && patch.informationCue == null)
                        return Malformed();
                    return Wrap(service.ConfigureScenario(id, patch.enabledObstacles,
                        patch.informationCue, seconds));
                }

                // Saved records are immutable (BR-04, FR-27).
                if (route.StartsWith(
                    "/session-records/", StringComparison.Ordinal))
                {
                    if (method != "GET")
                        return NotAllowed("GET");
                    var record = service.GetRecord(route.Substring("/session-records/".Length));
                    var response = Wrap(record);
                    if (record.IsSuccess)
                    {
                        response.Data = record.Value.Data;
                        response.ETag = record.Value.Checksum;
                    }
                    return response;
                }

                return NotFound("Unknown path.");
            }
            catch (Exception ex)
            {
                return Wrap(ErrorMapper.Map(ex));
            }
        }

        private static RouterResponse RecordPage(FacadeService service, string query)
        {
            string scenario = null, cursor = null;
            int limit = SessionRecordRepository.DefaultLimit;
            foreach (string pair in query.Split('&'))
            {
                if (pair.Length == 0) continue;
                int separator = pair.IndexOf('=');
                if (separator < 1) return Malformed();
                string value = Uri.UnescapeDataString(pair.Substring(separator + 1));
                switch (pair.Substring(0, separator))
                {
                    case "scenarioId": scenario = value; break;
                    case "cursor": cursor = value; break;
                    case "limit":
                        if (!int.TryParse(value, out limit)) return Malformed();
                        break;
                    default: return Malformed();
                }
            }
            return Wrap(service.ListSessionRecords(scenario, limit, cursor));
        }

        public static string CodeName(FacadeErrorCode code)
        {
            switch (code)
            {
                case FacadeErrorCode.MalformedRequest:
                    return "MALFORMED_REQUEST";
                case FacadeErrorCode.InvalidPin:
                    return "INVALID_PIN";
                case FacadeErrorCode.RoleNotPermitted:
                    return "ROLE_NOT_PERMITTED";
                case FacadeErrorCode.NotFound:
                    return "NOT_FOUND";
                case FacadeErrorCode.StateConflict:
                    return "STATE_CONFLICT";
                case FacadeErrorCode.NoActiveScenario:
                    return "NO_ACTIVE_SCENARIO";
                case FacadeErrorCode.SessionInProgress:
                    return "SESSION_IN_PROGRESS";
                case FacadeErrorCode.ValidationFailed:
                    return "VALIDATION_FAILED";
                case FacadeErrorCode.PinLocked:
                    return "PIN_LOCKED";
                case FacadeErrorCode.MethodNotAllowed:
                    return "METHOD_NOT_ALLOWED";
                case FacadeErrorCode.Internal:
                    return "INTERNAL";
                default:
                    return "";
            }
        }

        private static bool TryParse<T>(string body, out T value)
            where T : class
        {
            value = null;

            if (string.IsNullOrEmpty(body))
                return false;

            try
            {
                value = JsonUtility.FromJson<T>(body);
            }
            catch (ArgumentException)
            {
                return false;
            }

            return value != null;
        }

        private static RouterResponse Wrap(FacadeResult result)
        {
            return new RouterResponse
            {
                Status = result.Status,
                Code = result.Code,
                Message = result.Message,
                RetryAfterSec = result.RetryAfterSec
            };
        }

        private static RouterResponse Wrap<T>(FacadeResult<T> result)
        {
            RouterResponse response = Wrap((FacadeResult)result);
            if (result.IsSuccess)
                response.Data = result.Value;
            return response;
        }

        private static RouterResponse Error(
            FacadeStatus status,
            FacadeErrorCode code,
            string message)
        {
            return new RouterResponse
            {
                Status = status,
                Code = code,
                Message = message
            };
        }

        private static RouterResponse Malformed()
        {
            return Error(
                FacadeStatus.Malformed,
                FacadeErrorCode.MalformedRequest,
                "Invalid JSON body.");
        }

        private static RouterResponse NotFound(string message)
        {
            return Error(
                FacadeStatus.NotFound,
                FacadeErrorCode.NotFound,
                message);
        }

        private static RouterResponse NotAllowed(string allow)
        {
            RouterResponse r = Error(
                FacadeStatus.MethodNotAllowed,
                FacadeErrorCode.MethodNotAllowed,
                "Method not allowed.");
            r.Allow = allow;
            return r;
        }
    }
}
