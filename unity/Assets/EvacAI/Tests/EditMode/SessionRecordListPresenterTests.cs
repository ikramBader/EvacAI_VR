using System.Collections.Generic;
using NUnit.Framework;
using EvacAI.DataLogging;
using EvacAI.Facade;
using EvacAI.SummaryUI;

namespace EvacAI.Tests.EditMode
{
    public class SessionRecordListPresenterTests
    {
        private FakeFacade _facade;
        private SessionRecordListPresenter _presenter;

        private sealed class FakeFacade : ISessionRecordsFacade
        {
            public readonly List<SessionRecordSummary> Records =
                new List<SessionRecordSummary>();

            public FacadeStatus ListStatus = FacadeStatus.Ok;
            public FacadeStatus ExportStatus = FacadeStatus.Created;

            public string LastFilter;
            public ExportFormat LastFormat;
            public string[] LastExportIds;
            public int ExportCalls;

            public FacadeResult<SessionRecordPage> ListSessionRecords(
                string scenarioId, int limit, string cursor)
            {
                LastFilter = scenarioId;

                if (ListStatus != FacadeStatus.Ok)
                {
                    return FacadeResult<SessionRecordPage>.Failed(
                        ListStatus,
                        FacadeErrorCode.RoleNotPermitted,
                        "denied");
                }

                var matching = new List<SessionRecordSummary>();

                foreach (SessionRecordSummary s in Records)
                {
                    if (scenarioId == null ||
                        s.ScenarioId == scenarioId)
                    {
                        matching.Add(s);
                    }
                }

                int offset = cursor == null ? 0 : int.Parse(cursor);
                var items = new List<SessionRecordSummary>();

                for (int i = offset;
                     i < matching.Count && items.Count < limit;
                     i++)
                {
                    items.Add(matching[i]);
                }

                int end = offset + items.Count;

                return FacadeResult<SessionRecordPage>.Success(
                    new SessionRecordPage(
                        items,
                        end < matching.Count ? end.ToString() : null,
                        matching.Count));
            }

            public FacadeResult<ExportResult> ExportSessionData(
                ExportFormat format,
                IReadOnlyList<string> sessionIds)
            {
                ExportCalls++;
                LastFormat = format;
                LastExportIds = new string[sessionIds.Count];

                for (int i = 0; i < sessionIds.Count; i++)
                    LastExportIds[i] = sessionIds[i];

                if (ExportStatus != FacadeStatus.Created)
                {
                    return FacadeResult<ExportResult>.Failed(
                        ExportStatus,
                        FacadeErrorCode.ValidationFailed,
                        "damaged record");
                }

                return FacadeResult<ExportResult>.Created(
                    new ExportResult(
                        "exp-1",
                        format,
                        "C:/exports/exp-1",
                        sessionIds,
                        new[] { "x.json" }));
            }
        }

        [SetUp]
        public void SetUp()
        {
            _facade = new FakeFacade();
            _presenter = new SessionRecordListPresenter(_facade);
        }

        private void AddRecords(
            int count,
            string scenario = "drill_01",
            RecordIntegrity integrity = RecordIntegrity.Verified)
        {
            for (int i = 1; i <= count; i++)
            {
                _facade.Records.Add(new SessionRecordSummary(
                    "s" + (_facade.Records.Count + 1),
                    scenario,
                    2,
                    "2026-06-01T10:15:00Z",
                    "Completed",
                    "EXIT-B",
                    58.4f,
                    0.82f,
                    integrity));
            }
        }

        // ---------------- showing the list ----------------

        [Test]
        public void Refresh_ShowsRowsAndCounts()
        {
            AddRecords(3);

            _presenter.Refresh();

            Assert.AreEqual(3, _presenter.Rows.Count);
            Assert.AreEqual(3, _presenter.TotalCount);
            Assert.AreEqual(
                "Page 1 | 3 record(s) | 0 selected",
                _presenter.Status);

            Assert.AreEqual(
                "[ ] 2026-06-01 10:15 | drill_01 r2 | " +
                "Completed EXIT-B | 58.4s | 82%",
                _presenter.Rows[0].Text);
        }

        [Test]
        public void Refresh_NoRecords_SaysSo()
        {
            _presenter.Refresh();

            Assert.AreEqual(0, _presenter.Rows.Count);
            Assert.AreEqual("No saved session records.", _presenter.Status);
        }

        [Test]
        public void Refresh_WhenDenied_ShowsAMessageAndNoRows()
        {
            AddRecords(2);
            _facade.ListStatus = FacadeStatus.Forbidden;

            _presenter.Refresh();

            Assert.AreEqual(0, _presenter.Rows.Count);
            Assert.AreEqual(
                "Researcher access required.", _presenter.Status);
        }

        [Test]
        public void Rows_MarkChangedAndUnreadableRecords()
        {
            AddRecords(1, integrity: RecordIntegrity.Mismatch);
            _facade.Records.Add(new SessionRecordSummary(
                "bad1", null, 0, null, null, null, 0f, -1f,
                RecordIntegrity.Unreadable));

            _presenter.Refresh();

            Assert.IsTrue(_presenter.Rows[0].Text.EndsWith("| CHANGED"));
            Assert.AreEqual(
                "[ ] bad1 | unreadable record",
                _presenter.Rows[1].Text);
        }

        // ---------------- paging ----------------

        [Test]
        public void Paging_NextAndPrevious()
        {
            AddRecords(11);

            _presenter.Refresh();

            Assert.AreEqual(8, _presenter.Rows.Count);
            Assert.IsFalse(_presenter.CanPrevious);
            Assert.IsTrue(_presenter.CanNext);

            _presenter.Next();

            Assert.AreEqual(3, _presenter.Rows.Count);
            Assert.AreEqual(2, _presenter.PageNumber);
            Assert.AreEqual("s9", _presenter.Rows[0].SessionId);
            Assert.IsTrue(_presenter.CanPrevious);
            Assert.IsFalse(_presenter.CanNext);

            _presenter.Previous();

            Assert.AreEqual(1, _presenter.PageNumber);
            Assert.AreEqual("s1", _presenter.Rows[0].SessionId);
        }

        [Test]
        public void Next_OnTheLastPage_DoesNothing()
        {
            AddRecords(2);
            _presenter.Refresh();

            _presenter.Next();

            Assert.AreEqual(1, _presenter.PageNumber);
        }

        [Test]
        public void SetFilter_GoesBackToPageOne_AndFilters()
        {
            AddRecords(9, "drill_01");
            AddRecords(2, "drill_02");

            _presenter.Refresh();
            _presenter.Next();

            _presenter.SetFilter("drill_02");

            Assert.AreEqual("drill_02", _facade.LastFilter);
            Assert.AreEqual(1, _presenter.PageNumber);
            Assert.AreEqual(2, _presenter.TotalCount);

            _presenter.SetFilter("");

            Assert.AreEqual(null, _facade.LastFilter);
            Assert.AreEqual(11, _presenter.TotalCount);
        }

        // ---------------- selection and export ----------------

        [Test]
        public void Selection_IsKeptAcrossPages_AndMarksTheRow()
        {
            AddRecords(11);
            _presenter.Refresh();

            _presenter.ToggleSelection("s2");

            Assert.IsTrue(_presenter.Rows[1].Selected);
            Assert.IsTrue(_presenter.Rows[1].Text.StartsWith("[x] "));

            _presenter.Next();
            _presenter.ToggleSelection("s10");
            _presenter.Previous();

            Assert.AreEqual(2, _presenter.SelectedCount);
            Assert.IsTrue(_presenter.Rows[1].Selected);

            _presenter.ToggleSelection("s2");

            Assert.AreEqual(1, _presenter.SelectedCount);
            Assert.IsFalse(_presenter.Rows[1].Selected);
        }

        [Test]
        public void DamagedRecords_CannotBeSelected()
        {
            AddRecords(1, integrity: RecordIntegrity.Mismatch);
            _presenter.Refresh();

            _presenter.ToggleSelection("s1");

            Assert.AreEqual(0, _presenter.SelectedCount);
            Assert.IsTrue(_presenter.Status.Contains("cannot be exported"));
        }

        [Test]
        public void Export_WithNothingSelected_ShowsAMessage()
        {
            AddRecords(2);
            _presenter.Refresh();

            bool done = _presenter.ExportSelected(ExportFormat.Json);

            Assert.IsFalse(done);
            Assert.AreEqual(0, _facade.ExportCalls);
            Assert.AreEqual(
                "Select at least one record.", _presenter.Status);
        }

        [Test]
        public void Export_SendsTheSelectedIdsInOrder_AndClearsSelection()
        {
            AddRecords(5);
            _presenter.Refresh();

            _presenter.ToggleSelection("s4");
            _presenter.ToggleSelection("s2");

            bool done = _presenter.ExportSelected(ExportFormat.Csv);

            Assert.IsTrue(done);
            Assert.AreEqual(ExportFormat.Csv, _facade.LastFormat);
            Assert.AreEqual(2, _facade.LastExportIds.Length);
            Assert.AreEqual("s4", _facade.LastExportIds[0]);
            Assert.AreEqual("s2", _facade.LastExportIds[1]);

            Assert.AreEqual(0, _presenter.SelectedCount);
            Assert.AreEqual("C:/exports/exp-1", _presenter.LastExportDirectory);
            Assert.AreEqual(
                "Exported 2 record(s) as CSV to exp-1", _presenter.Status);
        }

        [Test]
        public void Export_Failure_ShowsTheErrorAndKeepsSelection()
        {
            AddRecords(2);
            _presenter.Refresh();
            _presenter.ToggleSelection("s1");
            _facade.ExportStatus = FacadeStatus.Invalid;

            bool done = _presenter.ExportSelected(ExportFormat.Json);

            Assert.IsFalse(done);
            Assert.AreEqual(1, _presenter.SelectedCount);
            Assert.AreEqual(
                "Failed (422): damaged record", _presenter.Status);
        }
    }
}
