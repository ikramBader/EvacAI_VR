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

        public void OnLoginPressed()
            => status.text = facade.Login(username.text, password.text) ? "Logged in" : "Invalid credentials";
    }
}
