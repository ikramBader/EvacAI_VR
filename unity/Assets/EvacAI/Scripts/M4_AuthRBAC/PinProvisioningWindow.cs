#if UNITY_EDITOR

using System;
using UnityEditor;
using UnityEngine;

namespace EvacAI.Auth
{
    public class PinProvisioningWindow : EditorWindow
    {
        private string pin = "";
        private string confirmation = "";
        private const int Iterations = 600000;

        [MenuItem("EvacAI/Security/Initialize PIN")]
        public static void Open()
        {
            GetWindow<PinProvisioningWindow>(
                "PIN Provisioning");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField(
                "Researcher PIN Setup",
                EditorStyles.boldLabel);

            pin = EditorGUILayout.PasswordField(
                "PIN", pin);

            confirmation = EditorGUILayout.PasswordField(
                "Confirm PIN", confirmation);

            if (GUILayout.Button("Initialize PIN"))
            {
                Initialize();
            }
        }

        private void Initialize()
        {
            try
            {
                if (pin.Length < 6 || pin.Length > 12)
                {
                    throw new ArgumentException(
                        "PIN must contain 6-12 digits.");
                }

                if (pin != confirmation)
                {
                    throw new ArgumentException(
                        "PIN confirmation does not match.");
                }

                var auth = new LocalAuthService();

                auth.InitializePin(pin, Iterations);

                EditorUtility.DisplayDialog(
                    "Success",
                    "Researcher PIN initialized.",
                    "OK");
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog(
                    "Initialization failed",
                    ex.Message,
                    "OK");
            }
            finally
            {
                pin = "";
                confirmation = "";
            }
        }
    }
}

#endif