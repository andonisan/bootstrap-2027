Feature: Who may do what
  Everyone signs in through the identity provider. A role there grants permissions here:
  a member reads and writes lists, and an administrator also manages the feature flags.
  Without a session the API says so, and it never sends the caller elsewhere.

  Scenario: Without a session the lists are not shown
    Given I am not signed in
    When I read the lists
    Then the request is refused as not signed in

  Scenario Outline: Only an administrator manages the feature flags
    Given I am signed in as <role>
    When I read the feature flags
    Then the request is <outcome>

    Examples:
      | role   | outcome               |
      | member | refused as forbidden  |
      | admin  | accepted              |

  Scenario: A member reads and writes lists
    Given I am signed in as member
    When I create the list "Groceries"
    Then the request is accepted
