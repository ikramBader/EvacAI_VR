using UnityEngine;
using UnityEngine.UI;

namespace EvacAI.SummaryUI
{
    public class PinPadView : MonoBehaviour
    {
        [SerializeField]
        private LoginView loginView;

        [SerializeField]
        private Button[] digitButtons;

        [SerializeField]
        private Button clearButton;

        [SerializeField]
        private Button backspaceButton;

        [SerializeField]
        private Button loginButton;

        private void Start()
        {
            if (loginView == null)
                return;

            if (digitButtons != null)
            {
                for (int i = 0;
                     i < digitButtons.Length && i < 10;
                     i++)
                {
                    string digit = i.ToString();

                    if (digitButtons[i] != null)
                    {
                        digitButtons[i].onClick.AddListener(
                            () => loginView.OnDigitPressed(digit));
                    }
                }
            }

            if (clearButton != null)
                clearButton.onClick.AddListener(
                    loginView.OnClearPressed);

            if (backspaceButton != null)
                backspaceButton.onClick.AddListener(
                    loginView.OnBackspacePressed);

            if (loginButton != null)
                loginButton.onClick.AddListener(
                    loginView.OnLoginPressed);
        }

        private void Update()
        {
            if (loginView == null)
                return;

            bool enabled = !loginView.IsLocked;

            if (digitButtons != null)
            {
                foreach (Button button in digitButtons)
                {
                    if (button != null)
                        button.interactable = enabled;
                }
            }

            if (clearButton != null)
                clearButton.interactable = enabled;

            if (backspaceButton != null)
                backspaceButton.interactable = enabled;

            if (loginButton != null)
                loginButton.interactable = enabled;
        }
    }
}