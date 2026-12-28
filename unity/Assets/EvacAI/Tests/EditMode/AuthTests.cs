using System;
using NUnit.Framework;
using EvacAI.Auth;
using EvacAI.Core;

public class AuthTests
{
    private const int TestIterations = 1000;

    [Test]
    public void ExistingManagedPinRemainsCompatible()
    {
        var verifier = new PinVerifier();
        var salt = verifier.GenerateSalt();
        using(var previous = new System.Security.Cryptography.Rfc2898DeriveBytes(
            "012345",salt,TestIterations,System.Security.Cryptography.HashAlgorithmName.SHA256))
            Assert.True(verifier.VerifyPin("012345",salt,TestIterations,previous.GetBytes(32)));
    }

    // PIN Verification

    [Test]
    public void CorrectPin_IsAccepted()
    {
        var verifier = new PinVerifier();
        byte[] salt = verifier.GenerateSalt();

        byte[] hash = verifier.HashPin(
            "123456", salt, TestIterations);

        Assert.IsTrue(verifier.VerifyPin(
            "123456", salt, TestIterations, hash));
    }

    [Test]
    public void IncorrectPin_IsRejected()
    {
        var verifier = new PinVerifier();
        byte[] salt = verifier.GenerateSalt();

        byte[] hash = verifier.HashPin(
            "123456", salt, TestIterations);

        Assert.IsFalse(verifier.VerifyPin(
            "654321", salt, TestIterations, hash));
    }

    [Test]
    public void EmptyPin_IsRejected()
    {
        var verifier = new PinVerifier();
        byte[] salt = verifier.GenerateSalt();

        byte[] hash = verifier.HashPin(
            "123456", salt, TestIterations);

        Assert.IsFalse(verifier.VerifyPin(
            "", salt, TestIterations, hash));
    }

    [Test]
    public void GeneratedSalt_HasCorrectSize()
    {
        var verifier = new PinVerifier();

        Assert.AreEqual(
            16, verifier.GenerateSalt().Length);
    }

    [Test]
    public void SamePin_WithDifferentSalts_ProducesDifferentHashes()
    {
        var verifier = new PinVerifier();

        byte[] salt1 = verifier.GenerateSalt();
        byte[] salt2 = verifier.GenerateSalt();

        byte[] hash1 = verifier.HashPin(
            "123456", salt1, TestIterations);

        byte[] hash2 = verifier.HashPin(
            "123456", salt2, TestIterations);

        CollectionAssert.AreNotEqual(hash1, hash2);
    }

    // Lockout Policy

    [Test]
    public void FourFailures_DoNotLockAuthentication()
    {
        var policy = new LockoutPolicy();

        for (int i = 0; i < 4; i++)
            policy.RegisterFailure();

        Assert.IsFalse(policy.IsLocked());
        Assert.AreEqual(4, policy.FailedAttempts);
    }

    [Test]
    public void FiveFailures_LockAuthentication()
    {
        var policy = new LockoutPolicy();

        for (int i = 0; i < 5; i++)
            policy.RegisterFailure();

        Assert.IsTrue(policy.IsLocked());
        Assert.AreEqual(5, policy.FailedAttempts);
        Assert.IsTrue(policy.LockUntil.HasValue);
    }

    [Test]
    public void LockoutDuration_IsThirtySeconds()
    {
        var policy = new LockoutPolicy();

        DateTime before = DateTime.UtcNow;

        for (int i = 0; i < 5; i++)
            policy.RegisterFailure();

        DateTime after = DateTime.UtcNow;

        Assert.IsTrue(policy.LockUntil.HasValue);

        Assert.GreaterOrEqual(
            policy.LockUntil.Value,
            before.AddSeconds(30));

        Assert.LessOrEqual(
            policy.LockUntil.Value,
            after.AddSeconds(30));
    }

    [Test]
    public void AdditionalFailure_DoesNotExtendLockout()
    {
        var policy = new LockoutPolicy();

        for (int i = 0; i < 5; i++)
            policy.RegisterFailure();

        DateTime? originalLockUntil = policy.LockUntil;

        policy.RegisterFailure();

        Assert.AreEqual(
            originalLockUntil, policy.LockUntil);

        Assert.AreEqual(5, policy.FailedAttempts);
    }

    [Test]
    public void Reset_ClearsFailedAttempts()
    {
        var policy = new LockoutPolicy();

        policy.RegisterFailure();
        policy.Reset();

        Assert.AreEqual(0, policy.FailedAttempts);
        Assert.IsFalse(policy.IsLocked());
    }

    [Test]
    public void ExpiredLockout_IsCleared()
    {
        var policy = new LockoutPolicy();

        policy.Restore(
            5, DateTime.UtcNow.AddSeconds(-1));

        Assert.IsFalse(policy.IsLocked());
        Assert.AreEqual(0, policy.FailedAttempts);
    }

    [Test]
    public void ActiveLockout_IsRestored()
    {
        var policy = new LockoutPolicy();

        policy.Restore(
            5, DateTime.UtcNow.AddSeconds(30));

        Assert.IsTrue(policy.IsLocked());
    }

    // RBAC

    [Test]
    public void DefaultRole_IsParticipant()
    {
        var context = new RoleContext();

        Assert.AreEqual(
            UserRole.Participant, context.CurrentRole);

        Assert.IsFalse(
            context.IsResearcherAuthenticated);
    }

    [Test]
    public void Participant_CannotExportData()
    {
        var context = new RoleContext();
        var guard = new AuthorizationGuard(context);

        Assert.IsFalse(
            guard.IsAllowed(Permission.ExportData));
    }

    [Test]
    public void Participant_CannotEditScenario()
    {
        var context = new RoleContext();
        var guard = new AuthorizationGuard(context);

        Assert.IsFalse(
            guard.IsAllowed(Permission.EditScenario));
    }

    [Test]
    public void Participant_CanRunSession()
    {
        var context = new RoleContext();
        var guard = new AuthorizationGuard(context);

        Assert.IsTrue(
            guard.IsAllowed(Permission.RunSession));
    }

    [Test]
    public void GuestMode_ClearsAuthentication()
    {
        var context = new RoleContext();

        context.EnterGuestMode();

        Assert.IsNull(context.ResearcherToken);

        Assert.AreEqual(
            UserRole.Participant, context.CurrentRole);

        Assert.IsFalse(
            context.IsResearcherAuthenticated);
    }
}
