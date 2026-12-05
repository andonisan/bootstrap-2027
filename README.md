# bootstrap-2027

A working app to start a new repository from: a task list whose changes notify people through an outbox. It is the 2027 edition; each year gets its own repository, and the year appears nowhere in the code.

- **Backend:** .NET 11, a modular monolith (`Bootstrap.*`), orchestrated with Aspire 17.
- **Frontend:** a React app in `apps/web`.
- **One command to run it:** `aspire start`. **One command to check it:** `aspire do ci`.

## Setup

```bash
mise install
aspire start
```

`aspire start` and the functional tests need a container runtime: Docker or Podman.

## Milestones

The app grows in steps, each one a tag:

1. **Todos:** lists and items, with due dates and assignees.
2. **Notifications:** the Todos module publishes events through an outbox; a worker turns them into mail, visible in Mailpit.
3. **Observability:** metrics with telemetry tests (outbox lag, mails sent and failed), and Grafana dashboards and alerts as code inside the AppHost.
4. **Chaos:** Aspire commands that break things (Mailpit down, lost or duplicated messages, a stopped worker), with a table of cases: the question, what breaks, and the behaviour before and after.

`AGENTS.md` says how to work in this repository, `ARCHITECTURE.md` how it is built, `DESIGN.md` how it looks, and `docs/decisions/` why it is the way it is.

## License

MIT, in `LICENSE`: use it, copy it and change it as you like. Copies keep the copyright notice.
