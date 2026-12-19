using System;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za validacijo registracije, branje Bearer žetona in robne primere AuthService (US01, US02).
/// </summary>
[TestClass]
public sealed class AuthValidationTests
{
    /// <summary>
    /// Uporabniško ime, krajše od 3 znakov, je zavrnjeno.
    /// </summary>
    [TestMethod]
    public void Test_ValidateRegistration_RejectsShortUsername()
    {
        Assert.IsNotNull(AuthEndpoints.ValidateRegistration(
            new RegisterRequest("ab", "user@example.com", "password")));
    }

    /// <summary>
    /// Registracija brez e-naslova je zavrnjena.
    /// </summary>
    [TestMethod]
    public void Test_ValidateRegistration_RejectsMissingEmail()
    {
        Assert.IsNotNull(AuthEndpoints.ValidateRegistration(
            new RegisterRequest("user123", " ", "password")));
    }

    /// <summary>
    /// Geslo, krajše od 6 znakov, je zavrnjeno.
    /// </summary>
    [TestMethod]
    public void Test_ValidateRegistration_RejectsShortPassword()
    {
        Assert.IsNotNull(AuthEndpoints.ValidateRegistration(
            new RegisterRequest("user123", "user@example.com", "12345")));
    }

    /// <summary>
    /// Veljavna registracija ne vrne napake.
    /// </summary>
    [TestMethod]
    public void Test_ValidateRegistration_AcceptsValidRequest()
    {
        Assert.IsNull(AuthEndpoints.ValidateRegistration(
            new RegisterRequest("user123", "user@example.com", "password")));
    }

    /// <summary>
    /// Brez glave Authorization žeton ne obstaja (null).
    /// </summary>
    [TestMethod]
    public void Test_ExtractBearerToken_ReturnsNullWhenHeaderMissing()
    {
        var context = new DefaultHttpContext();

        Assert.IsNull(AuthEndpoints.ExtractBearerToken(context.Request));
    }

    /// <summary>
    /// Predpona 'Bearer ' se odstrani ne glede na velike in male črke.
    /// </summary>
    [TestMethod]
    public void Test_ExtractBearerToken_RemovesBearerPrefixCaseInsensitively()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["Authorization"] = "bEaReR  abc-token  ";

        Assert.AreEqual("abc-token", AuthEndpoints.ExtractBearerToken(context.Request));
    }

    /// <summary>
    /// Glava brez predpone 'Bearer' se vrne obrezana.
    /// </summary>
    [TestMethod]
    public void Test_ExtractBearerToken_ReturnsNonBearerHeaderTrimmed()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["Authorization"] = "Basic abc-token ";

        Assert.AreEqual("Basic abc-token", AuthEndpoints.ExtractBearerToken(context.Request));
    }

    /// <summary>
    /// Prijava neznanega uporabnika vrne null.
    /// </summary>
    [TestMethod]
    public void Test_AuthService_LoginUnknownUser_ReturnsNull()
    {
        var service = new AuthService();

        Assert.IsNull(service.Login("unknown@example.com", "password"));
    }

    /// <summary>
    /// Odjava z neznanim žetonom vrne false.
    /// </summary>
    [TestMethod]
    public void Test_AuthService_LogoutUnknownToken_ReturnsFalse()
    {
        var service = new AuthService();

        Assert.IsFalse(service.Logout("not-a-token"));
    }

    /// <summary>
    /// Podvojeno uporabniško ime vrne konflikt.
    /// </summary>
    [TestMethod]
    public void Test_AuthService_RegisterDuplicateUsername_ReturnsConflict()
    {
        var service = new AuthService();
        service.Register("same-user", "first@example.com", "password");

        var result = service.Register("SAME-USER", "second@example.com", "password");

        Assert.IsFalse(result.Created);
        Assert.IsNotNull(result.Error);
        Assert.IsNull(result.User);
    }

    /// <summary>
    /// Neveljaven žeton ne vrne uporabnika.
    /// </summary>
    [TestMethod]
    public void Test_AuthService_GetUserByToken_InvalidTokenReturnsNull()
    {
        var service = new AuthService();

        Assert.IsNull(service.GetUserByToken("invalid-token"));
    }
}
