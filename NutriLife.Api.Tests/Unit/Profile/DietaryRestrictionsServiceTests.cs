using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za DietaryRestrictionsService: alergije, intolerance in prehranske želje (US06).
/// </summary>
[TestClass]
public class DietaryRestrictionsServiceTests
{
    /// <summary>
    /// Shranjevanje omejitev obreže presledke, odstrani podvojene vnose in jih vrne (US06).
    /// </summary>
    [TestMethod]
    public void Test_SetAndGet_ShouldNormalizeListsAndReturnSavedRestrictions()
    {
        var service = new DietaryRestrictionsService();
        var userId = Guid.NewGuid();

        var saved = service.Set(
            userId,
            new[] { " arašidi ", "Arašidi", "jajca" },
            new[] { " laktoza " },
            new[] { " vegetarijansko " },
            "  opomba  ");

        Assert.AreEqual(userId, saved.UserId);
        CollectionAssert.AreEqual(new[] { "arašidi", "jajca" }, saved.Allergies);
        CollectionAssert.AreEqual(new[] { "laktoza" }, saved.Intolerances);
        CollectionAssert.AreEqual(new[] { "vegetarijansko" }, saved.DietaryPreferences);
        Assert.AreEqual("opomba", saved.Notes);

        var fetched = service.Get(userId);
        Assert.IsNotNull(fetched);
        CollectionAssert.AreEqual(new[] { "arašidi", "jajca" }, fetched!.Allergies);
    }

    /// <summary>
    /// Delna sprememba neobstoječih omejitev vrne null.
    /// </summary>
    [TestMethod]
    public void Test_Update_WhenNotExists_ShouldReturnNull()
    {
        var service = new DietaryRestrictionsService();

        var result = service.Update(
            Guid.NewGuid(),
            new[] { "gluten" },
            null,
            null,
            null);

        Assert.IsNull(result);
    }

    /// <summary>
    /// Delna sprememba spremeni samo poslana polja.
    /// </summary>
    [TestMethod]
    public void Test_Update_WhenExists_ShouldModifyOnlyProvidedFields()
    {
        var service = new DietaryRestrictionsService();
        var userId = Guid.NewGuid();

        service.Set(
            userId,
            new[] { "arašidi" },
            new[] { "laktoza" },
            new[] { "brez svinjine" },
            "začetna opomba");

        var updated = service.Update(
            userId,
            null,
            new[] { "laktoza", "gluten" },
            null,
            null);

        Assert.IsNotNull(updated);
        CollectionAssert.AreEqual(new[] { "arašidi" }, updated!.Allergies);
        CollectionAssert.AreEqual(new[] { "laktoza", "gluten" }, updated.Intolerances);
        CollectionAssert.AreEqual(new[] { "brez svinjine" }, updated.DietaryPreferences);
        Assert.AreEqual("začetna opomba", updated.Notes);
    }

    /// <summary>
    /// Brisanje odstrani vse omejitve uporabnika.
    /// </summary>
    [TestMethod]
    public void Test_Delete_ShouldRemoveRestrictions()
    {
        var service = new DietaryRestrictionsService();
        var userId = Guid.NewGuid();

        service.Set(userId, new[] { "ribe" }, Array.Empty<string>(), Array.Empty<string>(), null);

        Assert.IsTrue(service.Delete(userId));
        Assert.IsNull(service.Get(userId));
        Assert.IsFalse(service.Delete(userId));
    }
}
