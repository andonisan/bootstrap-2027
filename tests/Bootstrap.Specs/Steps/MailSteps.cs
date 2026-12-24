using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Specs.Support;
using Reqnroll;

namespace Bootstrap.Specs.Steps;

[Binding]
public sealed class MailSteps(ScenarioState state)
{
    private static SpecsApp App => Hooks.App;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Given("{word} got the mail {string}")]
    [Then("{word} gets the mail {string}")]
    public async Task ThenGetsTheMail(string person, string subject) => Assert.Contains(subject, await MailsToAsync(person));

    [Then("{word} gets the mail {string} only once")]
    public async Task ThenGetsTheMailOnce(string person, string subject) =>
        Assert.Single(await MailsToAsync(person), sent => string.Equals(sent, subject, StringComparison.Ordinal));

    [Then("the mails to {word} are exactly:")]
    public async Task ThenTheMailsAreExactly(string person, DataTable expected) =>
        Assert.Equal(expected.Rows.Select(row => row["subject"]).Order(StringComparer.Ordinal), (await MailsToAsync(person)).Order(StringComparer.Ordinal));

    [Then("no mail is sent about {string}")]
    public async Task ThenNoMailIsSentAbout(string title)
    {
        await HandledAsync();
        Assert.Empty(await App.Mailpit.SubjectsAsync($"subject:\"{title}\"", Ct));
    }

    [When("the assignment of {string} arrives a second time")]
    public Task WhenTheAssignmentArrivesAgain(string title) => App.RedeliverAsync<Assignment>(state.Item(title), Ct);

    [When("the completion of {string} arrives a second time")]
    public Task WhenTheCompletionArrivesAgain(string title) => App.RedeliverAsync<Completion>(state.Item(title), Ct);

    private async Task<string[]> MailsToAsync(string person)
    {
        await HandledAsync();
        return await App.Mailpit.SubjectsSentToAsync(state.Address(person), Ct);
    }

    private async Task HandledAsync()
    {
        foreach (var item in state.Items)
            await App.HandledAsync(item, Ct);
    }
}
