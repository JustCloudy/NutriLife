using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za ProfileService: osebni podatki uporabnika (US03, US31).
/// </summary>
[TestClass]
public class ProfileServiceTests
{
    // ---- Shranjevanje ----

    /// <summary>
    /// Shranjevanje zapiše pravilne podatke za uporabnika.
    /// </summary>
    [TestMethod]
    public void Test_Set_SavesCorrectData()
    {
        var service = new ProfileService();
        var userId = Guid.NewGuid();

        var result = service.Set(userId, 30, TargetSex.Male, 180, 80);

        Assert.AreEqual(userId, result.UserId);
        Assert.AreEqual(30, result.Age);
        Assert.AreEqual(TargetSex.Male, result.Sex);
        Assert.AreEqual(180, result.HeightCm, 0.01);
        Assert.AreEqual(80, result.WeightKg, 0.01);
    }

    /// <summary>
    /// Branje vrne shranjen profil.
    /// </summary>
    [TestMethod]
    public void Test_Get_ReturnsSavedProfile()
    {
        var service = new ProfileService();
        var userId = Guid.NewGuid();
        service.Set(userId, 25, TargetSex.Female, 165, 60);

        var profile = service.Get(userId);

        Assert.IsNotNull(profile);
        Assert.AreEqual(25, profile.Age);
        Assert.AreEqual(TargetSex.Female, profile.Sex);
    }

    /// <summary>
    /// Brez profila branje vrne null.
    /// </summary>
    [TestMethod]
    public void Test_Get_NoProfile_ReturnsNull()
    {
        var service = new ProfileService();

        Assert.IsNull(service.Get(Guid.NewGuid()));
    }

    /// <summary>
    /// Nov profil zamenja obstoječega.
    /// </summary>
    [TestMethod]
    public void Test_Set_ReplacesExistingProfile()
    {
        var service = new ProfileService();
        var userId = Guid.NewGuid();

        service.Set(userId, 30, TargetSex.Male, 180, 80);
        service.Set(userId, 31, TargetSex.Male, 181, 78);

        var profile = service.Get(userId);

        Assert.AreEqual(31, profile!.Age);
        Assert.AreEqual(78, profile.WeightKg, 0.01);
    }

    /// <summary>
    /// Podatki enega uporabnika niso vidni drugemu.
    /// </summary>
    [TestMethod]
    public void Test_Get_SeparatesUsers()
    {
        var service = new ProfileService();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        service.Set(user1, 30, TargetSex.Male, 180, 80);
        service.Set(user2, 22, TargetSex.Female, 170, 62);

        Assert.AreEqual(30, service.Get(user1)!.Age);
        Assert.AreEqual(22, service.Get(user2)!.Age);
    }

    // ---- Urejanje posameznih polj ----

    /// <summary>
    /// Delna sprememba teže ne spremeni drugih polj.
    /// </summary>
    [TestMethod]
    public void Test_Update_ChangesOnlyWeight()
    {
        var service = new ProfileService();
        var userId = Guid.NewGuid();
        service.Set(userId, 30, TargetSex.Male, 180, 80);

        var result = service.Update(userId, null, null, null, 77.5);

        Assert.IsNotNull(result);
        Assert.AreEqual(77.5, result.WeightKg, 0.01);
        Assert.AreEqual(30, result.Age);
        Assert.AreEqual(TargetSex.Male, result.Sex);
        Assert.AreEqual(180, result.HeightCm, 0.01);
    }

    /// <summary>
    /// Delna sprememba lahko spremeni več polj hkrati.
    /// </summary>
    [TestMethod]
    public void Test_Update_ChangesMultipleFields()
    {
        var service = new ProfileService();
        var userId = Guid.NewGuid();
        service.Set(userId, 30, TargetSex.Male, 180, 80);

        var result = service.Update(userId, 31, TargetSex.Female, 175, null);

        Assert.AreEqual(31, result!.Age);
        Assert.AreEqual(TargetSex.Female, result.Sex);
        Assert.AreEqual(175, result.HeightCm, 0.01);
        Assert.AreEqual(80, result.WeightKg, 0.01);
    }

    /// <summary>
    /// Sprememba je vidna pri naslednjem branju.
    /// </summary>
    [TestMethod]
    public void Test_Update_IsVisibleInGet()
    {
        var service = new ProfileService();
        var userId = Guid.NewGuid();
        service.Set(userId, 30, TargetSex.Male, 180, 80);

        service.Update(userId, 35, null, null, null);

        Assert.AreEqual(35, service.Get(userId)!.Age);
    }

    /// <summary>
    /// Sprememba neobstoječega profila vrne null.
    /// </summary>
    [TestMethod]
    public void Test_Update_NoProfile_ReturnsNull()
    {
        var service = new ProfileService();

        Assert.IsNull(service.Update(Guid.NewGuid(), 30, null, null, null));
    }

    /// <summary>
    /// Sprememba ne vpliva na profil drugega uporabnika.
    /// </summary>
    [TestMethod]
    public void Test_Update_DoesNotAffectOtherUser()
    {
        var service = new ProfileService();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        service.Set(user1, 30, TargetSex.Male, 180, 80);
        service.Set(user2, 22, TargetSex.Female, 170, 62);

        service.Update(user1, null, null, null, 70);

        Assert.AreEqual(62, service.Get(user2)!.WeightKg, 0.01);
    }

    // ---- Validacija ----

    /// <summary>
    /// Veljavni podatki ne vrnejo napake.
    /// </summary>
    [TestMethod]
    public void Test_Validate_ValidData_ReturnsNull()
    {
        var request = new ProfileRequest(30, TargetSex.Male, 180, 80);

        Assert.IsNull(ProfileEndpoints.Validate(request));
    }

    /// <summary>
    /// Mejne vrednosti (najmanjše in največje) so veljavne.
    /// </summary>
    [TestMethod]
    public void Test_Validate_BoundaryValues_AreValid()
    {
        Assert.IsNull(ProfileEndpoints.Validate(new ProfileRequest(15, TargetSex.Male, 100, 20)));
        Assert.IsNull(ProfileEndpoints.Validate(new ProfileRequest(100, TargetSex.Female, 250, 500)));
    }

    /// <summary>
    /// Brez poslanih polj validacija ne vrne napake.
    /// </summary>
    [TestMethod]
    public void Test_Validate_NoFieldsSent_ReturnsNull()
    {
        // pri PATCH je lahko poslano le del polj; prazno zahtevo zavrne endpoint
        Assert.IsNull(ProfileEndpoints.Validate(new ProfileRequest(null, null, null, null)));
    }

    /// <summary>
    /// Neveljavna starost vrne napako.
    /// </summary>
    [TestMethod]
    public void Test_Validate_InvalidAge_ReturnsError()
    {
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(10, null, null, null)));
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(101, null, null, null)));
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(-5, null, null, null)));
    }

    /// <summary>
    /// Neveljavna višina vrne napako.
    /// </summary>
    [TestMethod]
    public void Test_Validate_InvalidHeight_ReturnsError()
    {
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(null, null, 50, null)));
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(null, null, 300, null)));
    }

    /// <summary>
    /// Neveljavna teža vrne napako.
    /// </summary>
    [TestMethod]
    public void Test_Validate_InvalidWeight_ReturnsError()
    {
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(null, null, null, 5)));
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(null, null, null, 600)));
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(null, null, null, -70)));
    }

    /// <summary>
    /// Nedefiniran spol vrne napako.
    /// </summary>
    [TestMethod]
    public void Test_Validate_UndefinedSex_ReturnsError()
    {
        Assert.IsNotNull(ProfileEndpoints.Validate(new ProfileRequest(null, (TargetSex)99, null, null)));
    }
}
