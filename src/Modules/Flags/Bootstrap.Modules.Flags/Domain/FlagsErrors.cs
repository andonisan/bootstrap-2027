using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Flags.Domain;

internal static class FlagsErrors
{
    public static class Codes
    {
        public const string Key = "flag.key";
        public const string NotFound = "flag.not_found";
        public const string InConfiguration = "flag.in_configuration";
        public const string NotSelectable = "flag.not_selectable";
        public const string Changed = "flag.changed";
        public const string Version = "flag.version";
        public const string State = "flag.state";
        public const string Audience = "flag.audience";
        public const string Role = "flag.role";
        public const string User = "flag.user";
        public const string Rollout = "flag.rollout";
        public const string Caller = "flag.caller";
    }

    public static class Rules
    {
        public static readonly RuleCode InConfiguration = new(Codes.InConfiguration);
        public static readonly RuleCode NotSelectable = new(Codes.NotSelectable);
    }

    public static Error InvalidKey => new Error.Validation(Codes.Key, $"A flag key is kebab-case, at most {FlagKey.MaxLength} characters.", "Key");

    public static Error NotFound => new Error.NotFound(Codes.NotFound, "The flag is not in the catalog.");

    public static Error InConfiguration => new Error.Rule(Rules.InConfiguration,
        "The state of a release or experiment flag is in the configuration of each deploy, not here.");

    public static Error NotSelectable => new Error.Rule(Rules.NotSelectable, "An ops flag is off or on for everyone; only a permission flag can be on for a selected audience.");

    public static Error.Conflict Changed => new(Codes.Changed, "Someone changed the flag since you read it. Its current state is in the answer: look at it and choose again.");

    public static Error MissingVersion => new Error.Validation(Codes.Version, "Send the version you read in If-Match, so a change made since then is not overwritten.", "IfMatch");

    public static Error InvalidState => new Error.Validation(Codes.State, "The state is Off, On or Selected.", "State");

    public static Error EmptyAudience => new Error.Validation(Codes.Audience, "Choose who the flag is on for: a role, a user or a percentage above 0.", "Audience");

    public static Error UnknownRole(string role, IEnumerable<string> known) =>
        new Error.Validation(Codes.Role, $"'{role}' is not a role. The roles are {string.Join(", ", known.Order(StringComparer.Ordinal))}.", "Roles");

    public static Error TooManyUsers => new Error.Validation(Codes.User, $"A flag is on for at most {UserList.MaxCount} users by id; use a role or a percentage for more.", "Users");

    public static Error InvalidUser => new Error.Validation(Codes.User,
        $"A user id is the opaque id of the identity provider, never a name or a mail address: at most {UserList.MaxLength} letters, digits and - _ . :, with at least one digit, one per line.", "Users");

    public static Error InvalidRollout => new Error.Validation(Codes.Rollout, "The percentage is a whole number from 0 to 100.", "Percentage");

    public static Error NoCaller => new Error.Validation(Codes.Caller, "A flag is changed by a signed-in user.", "User");
}
