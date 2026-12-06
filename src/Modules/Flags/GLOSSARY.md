# Flags

Flags keeps the state of the feature flags an admin changes from a screen, and who changed each one, when and from what to what. Which flags exist is not its business: the catalog in code says, and each module declares its own.

## Language

**Flag**:
A piece of the app that can be turned on or off without a deploy, declared in the catalog of a module with a **Key**, an owner and a **Kind**.

**Key**:
The name of a **Flag**, in kebab-case, the same in the API, the web and configuration.

**Kind**:
The purpose of a **Flag**: release (unfinished work), ops (an operator's switch), experiment (an A/B test) or permission (a piece some users get). Flags keeps a **Setting** only for ops and permission flags. The state of the other two is in configuration.

**Setting**:
The **State** and the **Audience** of one ops or permission **Flag**, with a version that a change is checked against.

**State**:
**Off**, **On** for everyone, or **Selected**: on for an **Audience**. An ops flag is never **Selected**.

**Audience**:
Who a **Selected** flag is on for: some **Roles**, some **Users** by their opaque id, and a **Rollout** of everyone else signed in.

**Roles**:
The roles of the identity provider a **Selected** flag is on for, such as admin or member.

**Users**:
The opaque ids of the signed-in users a **Selected** flag is on for. Never a name or a mail address.

**Rollout**:
The share of the other signed-in users, from 0 to 100 percent, a **Selected** flag is on for. The same user gets the same answer every time.

**Kill switch**:
A line of configuration that turns a **Flag** off whatever its **Setting** says. It always wins over the **Setting**.

**Audit**:
The record of every change to a **Setting**: **Who** made it, when, and the **State** and **Audience** before and after.

**Who**:
The opaque id of the signed-in user who changed a **Setting**. It is never a name or a mail address, and the **Audit** doesn't store personal data.
