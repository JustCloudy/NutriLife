using System;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za validacijo in delne spremembe prehranskih omejitev (US06).
/// </summary>
[TestClass]
public sealed class DietaryRestrictionsValidationTests
{
    /// <summary>
    /// Prazna alergija je zavrnjena.
    /// </summary>
    [TestMethod]
    public void Test_DietaryRestrictionsValidate_RejectsBlankAllergy()
    {
        Assert.IsNotNull(DietaryRestrictionsEndpoints.Validate(
            new DietaryRestrictionsRequest(new[] { "gluten", " " }, null, null, null)));
    }

    /// <summary>
    /// Prazna intoleranca je zavrnjena.
    /// </summary>
    [TestMethod]
    public void Test_DietaryRestrictionsValidate_RejectsBlankIntolerance()
    {
        Assert.IsNotNull(DietaryRestrictionsEndpoints.Validate(
            new DietaryRestrictionsRequest(null, new[] { "" }, null, null)));
    }

    /// <summary>
    /// Prazna prehranska želja je zavrnjena.
    /// </summary>
    [TestMethod]
    public void Test_DietaryRestrictionsValidate_RejectsBlankPreference()
    {
        Assert.IsNotNull(DietaryRestrictionsEndpoints.Validate(
            new DietaryRestrictionsRequest(null, null, new[] { " " }, null)));
    }

    /// <summary>
    /// Opomba, daljša od 500 znakov, je zavrnjena.
    /// </summary>
    [TestMethod]
    public void Test_DietaryRestrictionsValidate_RejectsLongNotes()
    {
        Assert.IsNotNull(DietaryRestrictionsEndpoints.Validate(
            new DietaryRestrictionsRequest(null, null, null, new string('x', 501))));
    }

    /// <summary>
    /// Veljavna zahteva in delna sprememba sta sprejeti.
    /// </summary>
    [TestMethod]
    public void Test_DietaryRestrictionsValidate_AcceptsValidRequestAndPatch()
    {
        Assert.IsNull(DietaryRestrictionsEndpoints.Validate(
            new DietaryRestrictionsRequest(new[] { "gluten" }, new[] { "laktoza" }, new[] { "vegan" }, "opomba")));
        Assert.IsNull(DietaryRestrictionsEndpoints.ValidatePatch(
            new DietaryRestrictionsPatchRequest(null, null, null, null)));
    }

    /// <summary>
    /// Delna sprememba lahko izprazni sezname in opombo.
    /// </summary>
    [TestMethod]
    public void Test_DietaryRestrictionsService_UpdateCanClearListsAndNotes()
    {
        var service = new DietaryRestrictionsService();
        var userId = Guid.NewGuid();
        service.Set(userId, new[] { "gluten" }, new[] { "lactose" }, new[] { "vegan" }, "note");

        var updated = service.Update(
            userId,
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            "   ");

        Assert.IsNotNull(updated);
        Assert.AreEqual(0, updated!.Allergies.Length);
        Assert.AreEqual(0, updated.Intolerances.Length);
        Assert.AreEqual(0, updated.DietaryPreferences.Length);
        Assert.IsNull(updated.Notes);
    }
}
