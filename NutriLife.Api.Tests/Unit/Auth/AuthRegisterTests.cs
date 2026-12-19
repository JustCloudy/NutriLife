using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za registracijo uporabnika v AuthService (US01).
/// </summary>
[TestClass]
public class AuthRegisterTests
{
    /// <summary>
    /// Registracija ustvari uporabnika in geslo shrani kot hash, ne v čistem besedilu (US01).
    /// </summary>
    [TestMethod]
    public void Test_Register_ValidData_CreatesUserAndHashesPassword()
    {
        var service = new AuthService();

        var (created, error, user) = service.Register("david123", "David@Example.com", "geslo123");

        Assert.IsTrue(created);
        Assert.IsNull(error);
        Assert.IsNotNull(user);
        Assert.AreEqual("david123", user.Username);
        Assert.AreEqual("david@example.com", user.Email);
        Assert.AreNotEqual("geslo123", user.PasswordHash);
    }

    /// <summary>
    /// Registracija z že uporabljenim e-naslovom ali imenom vrne napako.
    /// </summary>
    [TestMethod]
    public void Test_Register_DuplicateEmailOrUsername_ReturnsConflictError()
    {
        var service = new AuthService();
        service.Register("david123", "david@example.com", "geslo123");

        var (created, error, user) = service.Register("noviUporabnik", "david@example.com", "geslo456");

        Assert.IsFalse(created);
        Assert.IsNotNull(error);
        Assert.IsNull(user);
    }

    /// <summary>
    /// Neveljaven e-naslov vrne sporočilo o napaki.
    /// </summary>
    [TestMethod]
    public void Test_ValidateRegistration_InvalidEmail_ReturnsValidationMessage()
    {
        var request = new RegisterRequest("david123", "neveljaven-email", "geslo123");

        var error = AuthEndpoints.ValidateRegistration(request);

        Assert.IsNotNull(error);
    }
}
