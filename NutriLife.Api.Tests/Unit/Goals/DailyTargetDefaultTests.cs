using System;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za privzete vrednosti izračuna dnevnih ciljev (US05).
/// </summary>
[TestClass]
public sealed class DailyTargetDefaultTests
{
    /// <summary>
    /// Neznana stopnja aktivnosti uporabi privzeti faktor 1,2.
    /// </summary>
    [TestMethod]
    public void Test_DailyTargetService_GetActivityFactor_UnknownLevelUsesDefault()
    {
        Assert.AreEqual(1.2, DailyTargetService.GetActivityFactor((TargetActivityLevel)999));
    }
}
