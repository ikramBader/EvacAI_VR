using TMPro;
using UnityEngine;
using EvacAI.Facade;

namespace EvacAI.SummaryUI
{
    public class LoginView : MonoBehaviour
    {
        [SerializeField] private EvacAIFacade facade;
        [SerializeField] private TMP_InputField username;
        [SerializeField] private TMP_InputField password;
        [SerializeField] private TMP_Text status;
        [SerializeField] private GameObject researcherMenu;

        private int remainingSeconds;
        private float nextRefresh;

        public bool IsLocked => remainingSeconds > 0;
        private void Awake()
        {
            if (username != null)
                username.gameObject.SetActive(false);

            if (password != null)
            {
                password.contentType =
                    TMP_InputField.ContentType.Pin;

                password.text = string.Empty;
                password.ForceLabelUpdate();
            }

            SetResearcherMenu(false);
        }

        private void Start()
        {
            RefreshLockout();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh)
                return;

            nextRefresh = Time.unscaledTime + 1f;

            RefreshLockout();
        }

        private void RefreshLockout()
        {
            if (facade == null)
                return;

            int previous = remainingSeconds;

            remainingSeconds =
                facade.LockoutRemainingSeconds;

            bool locked = remainingSeconds > 0;

            if (password != null)
            {
                password.interactable = !locked;

                if (locked)
                    password.text = string.Empty;
            }

            if (locked)
            {
                SetResearcherMenu(false);

                if (status != null)
                    status.text =
                        $"Try again in {remainingSeconds}s";
            }
            else if (previous > 0)
            {
                if (status != null)
                    status.text = "Enter PIN";
            }
        }

        public void OnDigitPressed(string digit)
        {
            if (remainingSeconds > 0 ||
                password == null ||
                string.IsNullOrEmpty(digit) ||
                digit.Length != 1)
                return;

            if (digit[0] >= '0' && digit[0] <= '9')
                password.text += digit;
        }

        public void OnBackspacePressed()
        {
            if (remainingSeconds > 0 ||
                password == null ||
                password.text.Length == 0)
                return;

            password.text = password.text.Substring(
                0, password.text.Length - 1);
        }

        public void OnClearPressed()
        {
            if (password != null)
                password.text = string.Empty;
        }

        public void OnLoginPressed()
        {
            if (facade == null || password == null)
                return;

            RefreshLockout();

            if (remainingSeconds > 0)
                return;

            bool success =
                facade.LoginWithPin(password.text);

            OnClearPressed();
            SetResearcherMenu(success);

            if (status != null)
            {
                status.text = success
                    ? "Researcher access granted"
                    : "Access denied";
            }

            RefreshLockout();
        }

        public void OnLogoutPressed()
        {
            if (facade != null)
                facade.Logout();

            OnClearPressed();
            SetResearcherMenu(false);

            if (status != null)
                status.text = "Guest mode";

            RefreshLockout();
        }

        private void SetResearcherMenu(bool visible)
        {
            if (researcherMenu != null)
                researcherMenu.SetActive(visible);
        }
    }
}