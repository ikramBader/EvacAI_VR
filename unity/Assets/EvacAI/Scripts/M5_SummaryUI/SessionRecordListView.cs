using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EvacAI.DataLogging;
using EvacAI.Facade;

namespace EvacAI.SummaryUI
{
    /// <summary>
    /// M5 (EV-22): draws the researcher's saved-records list. All the
    /// logic is in SessionRecordListPresenter.
    ///
    /// Setup: add this component to an empty UI object under the
    /// researcher menu. Leave the fields empty and it builds a simple
    /// list with its own buttons; you can restyle it later by
    /// assigning your own objects to the fields. The list refreshes
    /// every time the researcher menu is shown.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SessionRecordListView : MonoBehaviour
    {
        [Header("Leave empty to build a default layout")]
        [SerializeField] private EvacAIFacade facade;
        [SerializeField] private RectTransform rowContainer;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button refreshButton;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button exportJsonButton;
        [SerializeField] private Button exportCsvButton;

        [Header("Default layout")]
        [SerializeField] private float rowHeight = 44f;

        private SessionRecordListPresenter _presenter;

        private void Awake()
        {
            if (rowContainer == null)
                BuildDefaultUi();

            Wire(refreshButton, delegate { Run(p => p.Refresh()); });
            Wire(previousButton, delegate { Run(p => p.Previous()); });
            Wire(nextButton, delegate { Run(p => p.Next()); });

            Wire(exportJsonButton, delegate
            {
                Run(p => p.ExportSelected(ExportFormat.Json));
            });

            Wire(exportCsvButton, delegate
            {
                Run(p => p.ExportSelected(ExportFormat.Csv));
            });
        }

        // Shown every time the researcher menu becomes visible.
        private void OnEnable()
        {
            _presenter = null;

            Run(p => p.Refresh());
        }

        private void Run(Action<SessionRecordListPresenter> action)
        {
            if (!EnsurePresenter())
                return;

            action(_presenter);
            Render();
        }

        private bool EnsurePresenter()
        {
            if (_presenter != null)
                return true;

            if (facade == null)
            {
#pragma warning disable CS0618
                facade = FindObjectOfType<EvacAIFacade>();
#pragma warning restore CS0618
            }

            if (facade == null)
            {
                SetStatus("EvacAIFacade not found in the scene.");
                return false;
            }

            _presenter = new SessionRecordListPresenter(facade);

            return true;
        }

        private void Render()
        {
            ClearRows();

            foreach (SessionRecordRow row in _presenter.Rows)
            {
                SessionRecordRow captured = row;

                CreateButton(
                    rowContainer,
                    "Row",
                    row.Text,
                    rowHeight,
                    delegate
                    {
                        Run(p => p.ToggleSelection(captured.SessionId));
                    });
            }

            SetStatus(_presenter.Status);

            SetInteractable(previousButton, _presenter.CanPrevious);
            SetInteractable(nextButton, _presenter.CanNext);
            SetInteractable(
                exportJsonButton, _presenter.SelectedCount > 0);
            SetInteractable(
                exportCsvButton, _presenter.SelectedCount > 0);
        }

        private void ClearRows()
        {
            if (rowContainer == null)
                return;

            for (int i = rowContainer.childCount - 1; i >= 0; i--)
                Destroy(rowContainer.GetChild(i).gameObject);
        }

        private void SetStatus(string text)
        {
            if (statusText != null)
                statusText.text = text;
        }

        private static void SetInteractable(Button button, bool value)
        {
            if (button != null)
                button.interactable = value;
        }

        private static void Wire(Button button, Action action)
        {
            if (button != null)
                button.onClick.AddListener(() => action());
        }

        // ------------------------------------------------------------
        // Default layout (only used when no objects are assigned)
        // ------------------------------------------------------------

        private void BuildDefaultUi()
        {
            var self = (RectTransform)transform;

            self.anchorMin = Vector2.zero;
            self.anchorMax = Vector2.one;
            self.offsetMin = Vector2.zero;
            self.offsetMax = Vector2.zero;

            ConfigureLayout(
                EnsureComponent<VerticalLayoutGroup>(gameObject), 8f);

            statusText = CreateText(
                transform, "Status", 22f, TextAlignmentOptions.Left);

            var rows = new GameObject(
                "Rows",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup));

            rows.transform.SetParent(transform, false);

            ConfigureLayout(
                rows.GetComponent<VerticalLayoutGroup>(), 4f);

            rowContainer = rows.GetComponent<RectTransform>();

            var bar = new GameObject(
                "Buttons",
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup));

            bar.transform.SetParent(transform, false);

            HorizontalLayoutGroup barLayout =
                bar.GetComponent<HorizontalLayoutGroup>();

            barLayout.spacing = 8f;
            barLayout.childControlWidth = true;
            barLayout.childControlHeight = true;
            barLayout.childForceExpandWidth = true;
            barLayout.childForceExpandHeight = false;

            refreshButton = CreateButton(
                bar.transform, "Refresh", "Refresh", rowHeight, null);

            previousButton = CreateButton(
                bar.transform, "Previous", "Previous", rowHeight, null);

            nextButton = CreateButton(
                bar.transform, "Next", "Next", rowHeight, null);

            exportJsonButton = CreateButton(
                bar.transform,
                "ExportJson",
                "Export JSON",
                rowHeight,
                null);

            exportCsvButton = CreateButton(
                bar.transform,
                "ExportCsv",
                "Export CSV",
                rowHeight,
                null);
        }

        private static T EnsureComponent<T>(GameObject go)
            where T : Component
        {
            T existing = go.GetComponent<T>();

            if (existing == null)
                existing = go.AddComponent<T>();

            return existing;
        }

        private static void ConfigureLayout(
            HorizontalOrVerticalLayoutGroup layout, float spacing)
        {
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            float size,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject(
                name,
                typeof(RectTransform),
                typeof(TextMeshProUGUI));

            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();

            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;

            return text;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            float height,
            Action onClick)
        {
            var go = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(LayoutElement));

            go.transform.SetParent(parent, false);

            Image image = go.GetComponent<Image>();

            image.color = new Color(0.18f, 0.18f, 0.22f, 0.95f);

            Button button = go.GetComponent<Button>();

            button.targetGraphic = image;

            go.GetComponent<LayoutElement>().preferredHeight = height;

            TMP_Text text = CreateText(
                go.transform,
                "Label",
                20f,
                TextAlignmentOptions.Left);

            text.enableAutoSizing = true;
            text.fontSizeMin = 12f;
            text.fontSizeMax = 20f;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.text = label;

            var rect = text.GetComponent<RectTransform>();

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(10f, 0f);
            rect.offsetMax = new Vector2(-10f, 0f);

            if (onClick != null)
                button.onClick.AddListener(() => onClick());

            return button;
        }
    }
}
