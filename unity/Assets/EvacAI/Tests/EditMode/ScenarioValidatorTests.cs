using NUnit.Framework;
using EvacAI.Core;
using EvacAI.Scenario;

public class ScenarioValidatorTests
{
    [Test]
    public void Valid_Scenario_ReturnsNull()
    {
        var s = new ScenarioData { Id = "x", AgentCount = 5, TimeLimitSeconds = 60 };
        s.Exits.Add("A");
        Assert.IsNull(ScenarioValidator.Validate(s));
    }

    [Test]
    public void NoExits_IsInvalid()
        => Assert.IsNotNull(ScenarioValidator.Validate(new ScenarioData { Id = "x" }));
}
