using System;
using System.IO;
using UnityEngine;

namespace EvacAI.Auth
{
    public class AuthConfigStore
    {
        private readonly string _filePath;

        public AuthConfigStore()
            : this(Path.Combine(
                Application.persistentDataPath,
                "EvacAI",
                "config",
                "auth.json"))
        {
        }

        internal AuthConfigStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException(
                    "Invalid file path.", nameof(filePath));

            _filePath = Path.GetFullPath(filePath);
        }

        public bool Exists()
        {
            return File.Exists(_filePath);
        }

        public AuthConfig Load()
        {
            string json = File.ReadAllText(_filePath);

            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidDataException(
                    "Authentication config is empty.");

            AuthConfig config =
                JsonUtility.FromJson<AuthConfig>(json);

            if (config == null)
                throw new InvalidDataException(
                    "Invalid authentication config.");

            return config;
        }

        public void Save(AuthConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            string directory =
                Path.GetDirectoryName(_filePath);

            Directory.CreateDirectory(directory);

            string json =
                JsonUtility.ToJson(config, true);

            string tempPath =
                _filePath + "." +
                Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                File.WriteAllText(tempPath, json);

                if (File.Exists(_filePath))
                    File.Replace(tempPath, _filePath, null);
                else
                    File.Move(tempPath, _filePath);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }
    }
}