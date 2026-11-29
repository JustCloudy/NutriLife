using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class DietaryRestrictionsServiceTests
{
    [TestMethod]
    public void SetAndGet_ShouldNormalizeListsAndReturnSavedRestrictions()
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

    [TestMethod]
    public void Update_WhenNotExists_ShouldReturnNull()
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

    [TestMethod]
    public void Update_WhenExists_ShouldModifyOnlyProvidedFields()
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

    [TestMethod]
    public void Delete_ShouldRemoveRestrictions()
    {
        var service = new DietaryRestrictionsService();
        var userId = Guid.NewGuid();

        service.Set(userId, new[] { "ribe" }, Array.Empty<string>(), Array.Empty<string>(), null);

        Assert.IsTrue(service.Delete(userId));
        Assert.IsNull(service.Get(userId));
        Assert.IsFalse(service.Delete(userId));
    }
}