using System;
using System.IO;
using NUnit.Framework;
using EvacAI.Auth;
using EvacAI.Core;

public class AuthIntegrationTests
{
    private const string CorrectPin = "123456";
    private const string WrongPin = "654321";
    private const int TestIterations = 1000;

    private string _testDirectory;
    private string _configPath;

    private AuthConfigStore _store;
    private LocalAuthService _auth;

    [SetUp]
    public void SetUp()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "EvacAI_AuthTests_" +
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_testDirectory);

        _configPath = Path.Combine(
            _testDirectory, "auth.json");

        _store = new AuthConfigStore(_configPath);

        _auth = new LocalAuthService(_store);

        _auth.InitializePin(
            CorrectPin, TestIterations);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, true);
        }
    }

    [Test]
    public void Initialization_CreatesAuthConfig()
    {
        Assert.IsTrue(File.Exists(_configPath));

        AuthConfig config = _store.Load();

        Assert.AreEqual(
            "PBKDF2-HMAC-SHA256", config.kdf);

        Assert.AreEqual(
            TestIterations, config.iterations);

        Assert.AreEqual(
            16, Convert.FromBase64String(
                config.salt).Length);

        Assert.AreEqual(
            32, Convert.FromBase64String(
                config.pinHash).Length);

        Assert.AreNotEqual(
            CorrectPin, config.pinHash);
    }

    [Test]
    public void CorrectPin_AuthenticatesResearcher()
    {
        Assert.IsTrue(
            _auth.TryLoginWithPin(CorrectPin));

        Assert.AreEqual(
            UserRole.Researcher, _auth.CurrentRole);

        Assert.IsTrue(
            _auth.IsResearcherAuthenticated);
    }

    [Test]
    public void WrongPin_RemainsParticipant()
    {
        Assert.IsFalse(
            _auth.TryLoginWithPin(WrongPin));

        Assert.AreEqual(
            UserRole.Participant, _auth.CurrentRole);

        Assert.IsFalse(
            _auth.IsResearcherAuthenticated);
    }

    [Test]
    public void FailedAttempt_IsPersisted()
    {
        _auth.TryLoginWithPin(WrongPin);

        AuthConfig config = _store.Load();

        Assert.AreEqual(
            1, config.failedAttempts);

        var restartedAuth =
            new LocalAuthService(_store);

        restartedAuth.TryLoginWithPin(WrongPin);

        Assert.AreEqual(
            2, _store.Load().failedAttempts);
    }

    [Test]
    public void FiveFailures_BlockCorrectPin()
    {
        for (int i = 0; i < 5; i++)
        {
            Assert.IsFalse(
                _auth.TryLoginWithPin(WrongPin));
        }

        Assert.IsFalse(
            _auth.TryLoginWithPin(CorrectPin));

        Assert.AreEqual(
            5, _store.Load().failedAttempts);

        Assert.IsFalse(
            _auth.IsResearcherAuthenticated);
    }

    [Test]
    public void Lockout_SurvivesServiceRestart()
    {
        for (int i = 0; i < 5; i++)
        {
            _auth.TryLoginWithPin(WrongPin);
        }

        var restartedAuth =
            new LocalAuthService(
                new AuthConfigStore(_configPath));

        Assert.IsFalse(
            restartedAuth.TryLoginWithPin(
                CorrectPin));

        Assert.IsFalse(
            restartedAuth.IsResearcherAuthenticated);
    }

    [Test]
    public void ExpiredLockout_AllowsCorrectPin()
    {
        for (int i = 0; i < 5; i++)
        {
            _auth.TryLoginWithPin(WrongPin);
        }

        AuthConfig config = _store.Load();

        config.lockUntil =
            DateTime.UtcNow.AddSeconds(-1)
                .ToString("O");

        _store.Save(config);

        Assert.IsTrue(
            _auth.TryLoginWithPin(CorrectPin));

        Assert.AreEqual(
            0, _store.Load().failedAttempts);
    }

    [Test]
    public void SuccessfulLogin_ResetsFailedAttempts()
    {
        _auth.TryLoginWithPin(WrongPin);
        _auth.TryLoginWithPin(WrongPin);

        Assert.IsTrue(
            _auth.TryLoginWithPin(CorrectPin));

        Assert.AreEqual(
            0, _store.Load().failedAttempts);
    }

    [Test]
    public void Researcher_CanExportData()
    {
        Assert.IsFalse(
            _auth.HasPermission(
                Permission.ExportData));

        Assert.IsTrue(
            _auth.TryLoginWithPin(CorrectPin));

        Assert.IsTrue(
            _auth.HasPermission(
                Permission.ExportData));
    }

    [Test]
    public void Logout_RevokesResearcherPermissions()
    {
        Assert.IsTrue(
            _auth.TryLoginWithPin(CorrectPin));

        _auth.Logout();

        Assert.AreEqual(
            UserRole.Participant, _auth.CurrentRole);

        Assert.IsFalse(
            _auth.IsResearcherAuthenticated);

        Assert.IsFalse(
            _auth.HasPermission(
                Permission.ExportData));
    }

    [Test]
    public void FailedLogin_RevokesPreviousAuthentication()
    {
        Assert.IsTrue(
            _auth.TryLoginWithPin(CorrectPin));

        Assert.IsFalse(
            _auth.TryLoginWithPin(WrongPin));

        Assert.IsFalse(
            _auth.IsResearcherAuthenticated);

        Assert.IsFalse(
            _auth.HasPermission(
                Permission.ExportData));
    }

    [Test]
    public void CorruptedConfig_DeniesAuthentication()
    {
        File.WriteAllText(
            _configPath, "invalid json");

        Assert.IsFalse(
            _auth.TryLoginWithPin(CorrectPin));

        Assert.AreEqual(
            UserRole.Participant, _auth.CurrentRole);

        Assert.IsFalse(
            _auth.IsResearcherAuthenticated);
    }
}