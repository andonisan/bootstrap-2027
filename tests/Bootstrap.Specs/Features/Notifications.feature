Feature: The assignee hears about their items
  Notifications mails an item's assignee when the item is assigned to them and when it is done.
  The events come from Todos through its outbox, which delivers each one at least once,
  so the same event can arrive twice. It never sends a second mail for it.

  Background:
    Given a list called "Moving house"

  Scenario: Adding an item with an assignee mails the assignee
    When I add "Book the van" for Ana, due on 2027-03-01
    Then Ana gets the mail "Assigned to you: Book the van"

  Scenario: Reassigning an item mails the new assignee
    Given the list has the item "Pack the books" assigned to Ana
    When I assign "Pack the books" to Bea
    Then Bea gets the mail "Assigned to you: Pack the books"

  Scenario: Completing an item mails the assignee that it is done
    Given the list has the item "Send the invites" assigned to Bea
    When I complete "Send the invites"
    Then Bea gets the mail "Done: Send the invites"

  Scenario: Completing an item nobody is assigned to mails nobody
    Given the list has the item "Order the coffee"
    When I complete "Order the coffee"
    Then no mail is sent about "Order the coffee"

  Scenario: An assignment that arrives twice mails once
    Given the list has the item "Water the plants" assigned to Carla
    When the assignment of "Water the plants" arrives a second time
    Then the mails to Carla are exactly:
      | subject                           |
      | Assigned to you: Water the plants |

  Scenario: A completion that arrives twice mails once
    Given the list has the item "Water the plants" assigned to Carla
    And Carla got the mail "Assigned to you: Water the plants"
    And I complete "Water the plants"
    When the completion of "Water the plants" arrives a second time
    Then the mails to Carla are exactly:
      | subject                           |
      | Assigned to you: Water the plants |
      | Done: Water the plants            |

  Scenario: Nudging an overdue item mails the assignee
    Given the list has the item "Book the hall" assigned to Bea and overdue
    When I nudge "Book the hall"
    Then Bea gets the mail "A nudge: Book the hall"

  Scenario: Nudging many times in a day mails once
    Given the list has the item "Book the hall" assigned to Carla and overdue
    When I nudge "Book the hall" 14 times
    Then Carla gets the mail "A nudge: Book the hall" only once

  Scenario: An item that is done is not nudged
    Given the list has the item "Book the hall" assigned to Bea and overdue
    And I complete "Book the hall"
    When I nudge "Book the hall"
    Then the request is refused by the rule "item.not_overdue"
