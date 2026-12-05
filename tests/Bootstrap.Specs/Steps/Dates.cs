using System.Globalization;
using Reqnroll;

namespace Bootstrap.Specs.Steps;

/// <summary>The {date} of a step: a calendar date written as 2027-03-01.</summary>
[Binding]
public static class Dates
{
    [StepArgumentTransformation(@"(\d{4}-\d{2}-\d{2})", Name = "date")]
    public static DateOnly Date(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
