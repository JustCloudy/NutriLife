using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za prijavo in odjavo v AuthService (US02).
/// </summary>
[TestClass]
public class AuthLoginLogoutTests
{
    /// <summary>
    /// Prijava s pravilnimi podatki vrne žeton in uporabnika (US02).
    /// </summary>
    [TestMethod]
    public void Test_Login_ValidCredentials_ReturnsTokenAndUser()
    {
        var service = new AuthService();
        service.Register("david123", "david@example.com", "geslo123");

        var result = service.Login("david@example.com", "geslo123");

        Assert.IsNotNull(result);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Value.Token));
        Assert.AreEqual("david123", result.Value.User.Username);
    }

    /// <summary>
    /// Prijava z napačnim geslom ne uspe.
    /// </summary>
    [TestMethod]
    public void Test_Login_WrongPassword_ReturnsNull()
    {
        var service = new AuthService();
        service.Register("david123", "david@example.com", "geslo123");

        var result = service.Login("david@example.com", "napacnoGeslo");

        Assert.IsNull(result);
    }

    /// <summary>
    /// Po odjavi žeton ni več veljaven.
    /// </summary>
    [TestMethod]
    public void Test_Logout_ActiveToken_InvalidatesSession()
    {
        var service = new AuthService();
        service.Register("david123", "david@example.com", "geslo123");
        var login = service.Login("david@example.com", "geslo123")!.Value;

        Assert.IsNotNull(service.GetUserByToken(login.Token));

        var loggedOut = service.Logout(login.Token);

        Assert.IsTrue(loggedOut);
        Assert.IsNull(service.GetUserByToken(login.Token));
    }
}
