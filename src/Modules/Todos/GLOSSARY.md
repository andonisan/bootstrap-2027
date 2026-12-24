# Todos

Todos holds the lists of a piece of work and the items in them: who each item is assigned to, when it is due, and whether it is done.

## Language

### Lists and items

**List**:
A named set of **Items** that belong to one piece of work.

**Item**:
One thing to do in a **List**, with a title. It can have an **Assignee** and a **Due date**.
_Avoid_: Todo, todo item

**Assignee**:
The person an **Item** is assigned to, written as a name or as a mail address.

**Assignment**:
An **Item** getting a new **Assignee**, either when it is added with one or when it changes hands. Clearing the **Assignee**, or naming the same one again, is not an assignment.

**Due date**:
The day by which an **Item** is meant to be **Done**.

**Overdue**:
An **Open** **Item** whose **Due date** has passed. A **Done** item is never overdue.

**Due soon**:
An **Open** **Item** whose **Due date** is today or tomorrow.

**Due-soon notice**:
The fact, told once per **Due date**, that an **Item** is **Due soon**.

**Overdue notice**:
The fact, told once per **Due date**, that an **Item** is **Overdue**.

**Nudge**:
Asking the **Assignee** of an **Overdue** **Item** about it. An **Item** is nudged at most once a day.

### Open and done

**Open**:
The state of an **Item** before its **Completion**, or after a **Reopen**. Every **Item** starts open.

**Done**:
The state of an **Item** after its **Completion**.
_Avoid_: Completed

**Completion**:
The moment an **Open** **Item** becomes **Done**. Completing a **Done** item again is not a new completion.

**Reopen**:
Making a **Done** **Item** **Open** again.
