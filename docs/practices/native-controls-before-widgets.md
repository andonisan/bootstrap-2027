---
id: native-controls-before-widgets
title: "Native controls before widgets in an admin form"
decisions: [flags-managed-from-a-screen]
rules: []
steps: [web-lint, web-test, e2e]
---

# Native controls before widgets in an admin form

## Essence

A form uses the platform's own controls: radios in a `fieldset` with a `legend`, a native `<dialog>`, visible labels, live regions that are in the page from the start, errors linked with `aria-describedby`, and buttons that are never disabled.

## The problem it solves here

A flag on the admin screen has three states: off, on, and on for a selected audience. A switch has two, and a custom one needs its role, its keyboard and its announcements written by hand. A disabled "Save" button while saving cannot be focused or explained, and a screen reader user is left wondering why nothing happens. A live region added at the moment of the message is often not announced. Here [`FlagForm.tsx`](../../apps/web/src/pages/flags/ui/FlagForm.tsx) draws the states as radios, and [`FlagsPage.tsx`](../../apps/web/src/pages/flags/ui/FlagsPage.tsx) keeps a polite status and an alert in the page from the first render and ignores a second submit instead of disabling the button.

## Sketch

```tsx
<fieldset>
  <legend>State of {flag.key}</legend>
  <label><input type="radio" name={name} value="Off" /> Off</label>
</fieldset>
<p role="status">{saved}</p>
<p role="alert">{conflict}</p>
```

## The cost

Native controls look like the platform unless they are styled, and `<dialog>` needs a polyfill in jsdom for the tests. Ignoring a double submit has to be done in code, where `disabled` was one attribute.

## The signal that it is missing

A `div` with `role="switch"` and an `onClick`. A modal library for a confirmation. "Save" greyed out with no reason. A toast that appears and nobody hears.

## When not to apply it

When no native control means the same thing, such as a tree view or a date range, a widget is the way, written to the ARIA Authoring Practices pattern and tested with a screen reader.

## What enforces it

- `web-lint` runs Biome's accessibility rules on the markup.
- `web-test` checks the screen by role and accessible name: the radios in their group, the dialogs, the status and alert regions empty from the start, the field errors and the enabled buttons.
- `e2e` runs axe on `/admin/flags` as the admin and changes a flag in a real browser.

## Where it comes from

Adrian Roselli, ["Under-Engineered Toggles"](https://adrianroselli.com/2019/08/under-engineered-toggles-too.html) and ["Don't Disable Form Controls"](https://adrianroselli.com/2024/02/dont-disable-form-controls.html), and Sara Soueidan on live regions that exist before their message. Dominik Dorfmeister (TkDodo), ["React Query and Forms"](https://tkdodo.eu/blog/react-query-and-forms), on loading the server's values before the form and resetting it after a save.

## Decision

[Feature flags: kinds, ops and permission state in the database, managed from a screen](../decisions/2026-12-06-flags-managed-from-a-screen.md).
