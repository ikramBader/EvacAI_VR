using System.Collections.Generic;
using System.Globalization;
using EvacAI.DataLogging;
using EvacAI.Facade;

namespace EvacAI.SummaryUI
{
    /// <summary>One line in the saved-records list.</summary>
    public sealed class SessionRecordRow
    {
        public string SessionId { get; }
        public string Text { get; }
        public bool Selected { get; }

        /// <summary>False for damaged or changed records.</summary>
        public bool Selectable { get; }

        public SessionRecordRow(
            string sessionId,
            string text,
            bool selected,
            bool selectable)
        {
            SessionId = sessionId;
            Text = text;
            Selected = selected;
            Selectable = selectable;
        }
    }

    /// <summary>
    /// M5 (EV-22, FR-48): the logic of the researcher's saved-records
    /// list. Plain C# with no Unity types, so it can be unit-tested.
    /// SessionRecordListView draws it. It talks to the facade only
    /// and only reads records; exporting makes copies (EV-21).
    /// </summary>
    public sealed class SessionRecordListPresenter
    {
        public const int PageSize = 8;

        private readonly ISessionRecordsFacade _facade;
        private readonly List<string> _selection = new List<string>();
        private readonly List<string> _cursors = new List<string>();

        private int _pageIndex;
        private string _nextCursor;

        private static readonly IReadOnlyList<SessionRecordRow> NoRows =
            new List<SessionRecordRow>();

        public SessionRecordListPresenter(ISessionRecordsFacade facade)
        {
            _facade = facade
                ?? throw new System.ArgumentNullException(
                    nameof(facade));

            _cursors.Add(null);
            Rows = NoRows;
            Status = string.Empty;
        }

        /// <summary>Null means all scenarios.</summary>
        public string ScenarioFilter { get; private set; }

        public IReadOnlyList<SessionRecordRow> Rows { get; private set; }

        public string Status { get; private set; }

        public int TotalCount { get; private set; }

        public int PageNumber
        {
            get { return _pageIndex + 1; }
        }

        public bool CanPrevious
        {
            get { return _pageIndex > 0; }
        }

        public bool CanNext
        {
            get { return _nextCursor != null; }
        }

        public int SelectedCount
        {
            get { return _selection.Count; }
        }

        /// <summary>Folder of the last successful export, or null.</summary>
        public string LastExportDirectory { get; private set; }

        // ------------------------------------------------------------

        public void Refresh()
        {
            FacadeResult<SessionRecordPage> result =
                _facade.ListSessionRecords(
                    ScenarioFilter,
                    PageSize,
                    _cursors[_pageIndex]);

            if (!result.IsSuccess)
            {
                Rows = NoRows;
                _nextCursor = null;
                TotalCount = 0;
                Status = Describe(result);
                return;
            }

            SessionRecordPage page = result.Value;
            var rows = new List<SessionRecordRow>();

            foreach (SessionRecordSummary s in page.Items)
            {
                bool selected = _selection.Contains(s.SessionId);

                rows.Add(new SessionRecordRow(
                    s.SessionId,
                    FormatRow(s, selected),
                    selected,
                    s.CanExport));
            }

            Rows = rows;
            _nextCursor = page.NextCursor;
            TotalCount = page.TotalCount;

            Status = page.TotalCount == 0
                ? "No saved session records."
                : "Page " + PageNumber +
                  " | " + page.TotalCount + " record(s)" +
                  " | " + _selection.Count + " selected";
        }

        public void Next()
        {
            if (_nextCursor == null)
                return;

            _pageIndex++;

            if (_cursors.Count <= _pageIndex)
                _cursors.Add(_nextCursor);
            else
                _cursors[_pageIndex] = _nextCursor;

            Refresh();
        }

        public void Previous()
        {
            if (_pageIndex == 0)
                return;

            _pageIndex--;
            Refresh();
        }

        /// <summary>Changes the scenario filter and goes to page 1.</summary>
        public void SetFilter(string scenarioId)
        {
            ScenarioFilter = string.IsNullOrEmpty(scenarioId)
                ? null
                : scenarioId;

            _pageIndex = 0;
            _cursors.Clear();
            _cursors.Add(null);

            Refresh();
        }

        public void ToggleSelection(string sessionId)
        {
            SessionRecordRow row = FindRow(sessionId);

            if (row == null)
                return;

            if (!row.Selectable)
            {
                Status =
                    "This record is damaged or was changed. " +
                    "It cannot be exported.";
                return;
            }

            if (!_selection.Remove(sessionId))
                _selection.Add(sessionId);

            // Reload the current page so the [x] marks are redrawn.
            Refresh();
        }

        /// <summary>
        /// Exports the selected records (FR-48). Returns true when an
        /// export folder was created.
        /// </summary>
        public bool ExportSelected(ExportFormat format)
        {
            if (_selection.Count == 0)
            {
                Status = "Select at least one record.";
                return false;
            }

            int count = _selection.Count;

            FacadeResult<ExportResult> result =
                _facade.ExportSessionData(
                    format, _selection.ToArray());

            if (!result.IsSuccess)
            {
                Status = Describe(result);
                return false;
            }

            LastExportDirectory = result.Value.Directory;
            _selection.Clear();

            Refresh();

            Status = "Exported " + count + " record(s) as " +
                     format.ToString().ToUpperInvariant() +
                     " to " + result.Value.ExportId;

            return true;
        }

        // ------------------------------------------------------------

        private SessionRecordRow FindRow(string sessionId)
        {
            foreach (SessionRecordRow row in Rows)
            {
                if (row.SessionId == sessionId)
                    return row;
            }

            return null;
        }

        private static string Describe(FacadeResult result)
        {
            if (result.Status == FacadeStatus.Forbidden)
                return "Researcher access required.";

            if (result.Code == FacadeErrorCode.ExportWriteFailed)
                return "Export could not be written.";

            return "Failed (" + (int)result.Status + "): " +
                   result.Message;
        }

        private static string FormatRow(
            SessionRecordSummary s, bool selected)
        {
            string mark = selected ? "[x] " : "[ ] ";

            if (s.Integrity == RecordIntegrity.Unreadable)
                return mark + s.SessionId + " | unreadable record";

            string text =
                mark +
                ShortTime(s.Timestamp) +
                " | " + s.ScenarioId + " r" +
                s.ScenarioRevision.ToString(
                    CultureInfo.InvariantCulture) +
                " | " + s.Outcome +
                " " + s.ExitReached +
                " | " + s.CompletionTimeSec.ToString(
                    "0.0", CultureInfo.InvariantCulture) + "s" +
                " | " + Efficiency(s.PathEfficiency);

            if (s.Integrity == RecordIntegrity.Mismatch)
                text += " | CHANGED";

            return text;
        }

        // 2026-06-01T10:15:00Z -> 2026-06-01 10:15
        private static string ShortTime(string iso)
        {
            if (string.IsNullOrEmpty(iso))
                return "-";

            return iso.Length >= 16
                ? iso.Substring(0, 16).Replace('T', ' ')
                : iso;
        }

        private static string Efficiency(float value)
        {
            return value < 0f
                ? "-"
                : (value * 100f).ToString(
                      "0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
