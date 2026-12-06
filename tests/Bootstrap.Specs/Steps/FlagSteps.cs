using Bootstrap.Specs.Support;
using Reqnroll;

namespace Bootstrap.Specs.Steps;

[Binding]
public sealed class FlagSteps(ScenarioState state)
{
    [Given("due dates are turned off")]
    public void GivenDueDatesAreTurnedOff() => state.TurnDueDatesOff();
}
