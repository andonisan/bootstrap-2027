Feature: Lists and their items
  A list holds the items of one piece of work. An item has a title, and can have an assignee
  and a due date. It stays open until someone completes it.

  Background:
    Given a list called "Moving house"

  Scenario: An item is added open, with its assignee and its due date
    When I add "Book the van" for Ana, due on 2027-03-01
    Then the request is accepted
    And the list has 1 item
    And "Book the van" is open, assigned to Ana and due on 2027-03-01

  Scenario: Completing an item marks it done and counts it in the list
    Given the list has the item "Pack the books"
    And the list has the item "Return the keys"
    When I complete "Pack the books"
    Then "Pack the books" is done
    And the list shows 1 of 2 items done

  Scenario: Completing a done item again changes nothing
    Given the list has the item "Pack the books"
    And I complete "Pack the books"
    When I complete "Pack the books" again
    Then the request is accepted
    And "Pack the books" keeps the time it was first completed
    And the list shows 1 of 1 items done

  Scenario: An item changes hands
    Given the list has the item "Pack the books" assigned to Ana
    When I assign "Pack the books" to Bea
    Then "Pack the books" is assigned to Bea

  Scenario: An open item past its due date is overdue
    Given the list has the item "Return the keys"
    When I set the due date of "Return the keys" to 2000-01-01
    Then "Return the keys" is overdue

  Scenario: With due dates turned off, an item's due date cannot be changed
    Given the list has the item "Return the keys" due on 2027-03-01
    And due dates are turned off
    When I set the due date of "Return the keys" to 2027-04-01
    Then the request is refused as not found
    And "Return the keys" is still due on 2027-03-01

  Scenario: A done item is never overdue
    Given the list has the item "Return the keys" due on 2000-01-01
    When I complete "Return the keys"
    Then "Return the keys" is not overdue

  Scenario Outline: The title is required and at most 200 characters long
    When I add an item with a title of <length> characters
    Then the request is <outcome>

    Examples:
      | length | outcome                              |
      | 0      | refused, with an error on Title      |
      | 1      | accepted                             |
      | 200    | accepted                             |
      | 201    | refused, with an error on Title      |

  Scenario Outline: An assignee name is at most 64 characters long
    Given the list has the item "Pack the books"
    When I assign "Pack the books" to a name of <length> characters
    Then the request is <outcome>

    Examples:
      | length | outcome                              |
      | 64     | accepted                             |
      | 65     | refused, with an error on Assignee   |

  Scenario: A list holds at most 200 items
    Given the list already has 200 items
    When I add the item "One more"
    Then the request is refused by the rule "list.full"
    And the list has 200 items

  Scenario: An item the list does not have cannot be completed
    When I complete an item the list does not have
    Then the request is refused as not found
