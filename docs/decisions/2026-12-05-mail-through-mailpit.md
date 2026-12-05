---
id: mail-through-mailpit
title: "Mail through Mailpit, sent with System.Net.Mail"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-functional, e2e]
scope: ["src/Modules/Notifications/Bootstrap.Modules.Notifications/Email/**", src/Bootstrap.AppHost/AppHost.cs]
modules: [Notifications]
tags: [mail]
---

# Mail through Mailpit, sent with System.Net.Mail

## Context

Notifications sends mail. In development and in the tests the mail has to go somewhere a person and a test can read it, without a real provider.

## Decision

- **Mailpit, through CommunityToolkit.Aspire.Hosting.MailPit 17.0.0** (published 2026-11-20, two weeks before it was added, and built for Aspire 17). `AppHost.cs` adds the `mailpit` resource, and the API references it and waits for it. The integration sets `ConnectionStrings:mailpit` to `Endpoint=smtp://host:port`, and the dashboard links to Mailpit's web UI.
- **System.Net.Mail's `SmtpClient`, behind `IEmailSender`.** Mailpit takes plain SMTP, without TLS or a login, and `SmtpClient` speaks it without a package. Microsoft's docs recommend MailKit for new code because `SmtpClient` lacks some modern protocols, OAuth among them. When a real provider needs one of those, MailKit replaces one class, `SmtpEmailSender`. MailKit 5.0.0 was 25 days old and a new major version, and MailKit 4 brings BouncyCastle with it.
- **The recipient comes from the assignee.** Todos keeps the assignee as free text of up to 64 characters. An assignee with an `@` is used as the address. Otherwise the module adds a configured domain (`Notifications:AssigneeDomain`, `bootstrap.test` by default, a domain reserved for tests), so `ana` gets mail at `ana@bootstrap.test`. When the result is not a valid address, the module doesn't send anything.
- **Mailpit in the tests.** The `test-functional` step starts a Mailpit container (`axllent/mailpit:v1.31.2`, the tag the integration uses) next to SQL Server. The Notifications functional tests drive the Todos API and read what arrived through Mailpit's HTTP API. The e2e host starts the whole AppHost, Mailpit included, and one Playwright test assigns an item in the browser and waits for the mail in Mailpit.

## Consequences

- The web stays as it was. It already had the assignee field, and a user name or an address both work in it.
- The Todos functional tests get the Mailpit variables too, because the server cannot start without `ConnectionStrings:mailpit`.
- Mailpit keeps mail in memory for the length of an `aspire start`. A new run starts with an empty mailbox.
