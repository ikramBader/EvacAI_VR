using NUnit.Framework;
using EvacAI.Auth;
using EvacAI.Core;

public class AuthTests
{
    [Test]
    public void Login_WithCorrectPassword_ReturnsRole()
    {
        var a = new LocalAuthService();
        a.AddUser("u", "pw", UserRole.Researcher);
        Assert.IsTrue(a.TryLogin("u", "pw", out var role));
        Assert.AreEqual(UserRole.Researcher, role);
    }

    [Test]
    public void Participant_CannotExportData()
    {
        var a = new LocalAuthService();
        Assert.IsFalse(a.IsAllowed(UserRole.Participant, Permission.ExportData));
    }
}
