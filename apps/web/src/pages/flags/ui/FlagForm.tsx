import { useId, useRef, useState } from 'react';
import { Button, Checkbox, TextInput } from '@/shared/ui';
import type { AdminFlag, FlagChoice, FlagState } from '../api/flagsApi';
import { describeState, lines } from './describe';

export type FieldErrors = Record<string, string[]>;

interface Props {
  flag: AdminFlag;
  roles: string[];
  errors: FieldErrors;
  failure: string | null;
  onSave: (choice: FlagChoice) => void;
}

/** A field's message, tied to its controls by aria-describedby. Not an alert: the page has one, for the 409 only. */
function FieldMessage({ id, message }: { id: string; message?: string }) {
  return message ? (
    <p id={id} className="text-sm text-danger">
      {message}
    </p>
  ) : null;
}

const invalid = (message?: string, id?: string) =>
  message ? { 'aria-invalid': true as const, 'aria-describedby': id } : { 'aria-invalid': false as const };

function StateField(props: {
  id: string;
  flag: AdminFlag;
  value: FlagState;
  error?: string;
  onChange: (state: FlagState) => void;
}) {
  const { id, flag, value, error, onChange } = props;
  return (
    <fieldset className="flex flex-wrap gap-4" aria-describedby={error ? `${id}-state-error` : undefined}>
      <legend className="mb-1 text-sm font-medium">State of {flag.key}</legend>
      {flag.states.map((state) => (
        <label key={state} className="flex items-center gap-2 text-sm">
          <input
            type="radio"
            name={`${id}-state`}
            value={state}
            checked={value === state}
            onChange={() => onChange(state)}
            className="size-4 accent-[var(--primary)]"
          />
          {state}
        </label>
      ))}
      <FieldMessage id={`${id}-state-error`} message={error} />
    </fieldset>
  );
}

interface AudienceProps {
  id: string;
  roles: string[];
  chosen: string[];
  users: string;
  percentage: string;
  errors: FieldErrors;
  onRoles: (roles: string[]) => void;
  onUsers: (users: string) => void;
  onPercentage: (percentage: string) => void;
}

function AudienceFields({ id, roles, chosen, users, percentage, errors, ...on }: AudienceProps) {
  const audience = errors.Audience?.[0];
  const toggle = (role: string, checked: boolean) =>
    on.onRoles(checked ? [...chosen, role] : chosen.filter((each) => each !== role));
  return (
    <fieldset className="flex flex-col gap-3" aria-describedby={audience ? `${id}-audience-error` : undefined}>
      <legend className="mb-1 text-sm font-medium">Who it is on for</legend>
      <FieldMessage id={`${id}-audience-error`} message={audience} />
      <div className="flex flex-wrap gap-4">
        {roles.map((role) => (
          <span key={role} className="flex items-center gap-2 text-sm">
            <Checkbox
              id={`${id}-role-${role}`}
              checked={chosen.includes(role)}
              onChange={(event) => toggle(role, event.target.checked)}
              {...invalid(errors.Roles?.[0] ?? audience, errors.Roles ? `${id}-roles-error` : `${id}-audience-error`)}
            />
            <label htmlFor={`${id}-role-${role}`}>Everyone with the role {role}</label>
          </span>
        ))}
      </div>
      <FieldMessage id={`${id}-roles-error`} message={errors.Roles?.[0]} />
      <label className="flex flex-col gap-1 text-sm" htmlFor={`${id}-users`}>
        User ids, one per line
      </label>
      <textarea
        id={`${id}-users`}
        rows={3}
        value={users}
        onChange={(event) => on.onUsers(event.target.value)}
        className="rounded-md border border-input bg-surface px-3 py-2 text-sm text-foreground"
        {...invalid(errors.Users?.[0] ?? audience, errors.Users ? `${id}-users-error` : `${id}-audience-error`)}
      />
      <FieldMessage id={`${id}-users-error`} message={errors.Users?.[0]} />
      <label className="text-sm" htmlFor={`${id}-percentage`}>
        Share of everyone else signed in, in percent
      </label>
      <TextInput
        id={`${id}-percentage`}
        type="number"
        min={0}
        max={100}
        value={percentage}
        onChange={(event) => on.onPercentage(event.target.value)}
        className="w-24"
        {...invalid(
          errors.Percentage?.[0] ?? audience,
          errors.Percentage ? `${id}-percentage-error` : `${id}-audience-error`,
        )}
      />
      <FieldMessage id={`${id}-percentage-error`} message={errors.Percentage?.[0]} />
    </fieldset>
  );
}

/**
 * The form of one ops or permission flag. It starts from the server's values: the page gives it a key with the
 * version, so a save or a conflict that brings a new version starts it again from them. Saving asks first, in a native
 * dialog. The button is never disabled; the page refuses a second save while one is on its way.
 */
export function FlagForm({ flag, roles, errors, failure, onSave }: Props) {
  const id = useId();
  const confirm = useRef<HTMLDialogElement>(null);
  const [state, setState] = useState<FlagState>(flag.state ?? 'Off');
  const [chosen, setChosen] = useState(flag.audience.roles);
  const [users, setUsers] = useState(flag.audience.users.join('\n'));
  const [percentage, setPercentage] = useState(String(flag.audience.percentage));
  const choice: FlagChoice =
    state === 'Selected'
      ? { state, roles: chosen, users: lines(users), percentage: Number(percentage) }
      : { state, roles: [], users: [], percentage: 0 };

  return (
    <form
      noValidate
      aria-label={`Change ${flag.key}`}
      className="flex flex-col gap-3"
      onSubmit={(event) => {
        event.preventDefault();
        confirm.current?.showModal();
      }}
    >
      <StateField id={id} flag={flag} value={state} error={errors.State?.[0]} onChange={setState} />
      {state === 'Selected' && (
        <AudienceFields
          id={id}
          roles={roles}
          chosen={chosen}
          users={users}
          percentage={percentage}
          errors={errors}
          onRoles={setChosen}
          onUsers={setUsers}
          onPercentage={setPercentage}
        />
      )}
      {failure && <p className="text-sm text-danger">{failure}</p>}
      <div>
        <Button type="submit">Save {flag.key}</Button>
      </div>
      <dialog
        ref={confirm}
        aria-labelledby={`${id}-confirm`}
        className="m-auto rounded-lg border border-border bg-surface p-4 text-foreground backdrop:bg-black/50"
      >
        <p id={`${id}-confirm`} className="mb-4 text-sm">
          Change {flag.key} from {describeState(flag.state, flag.audience)} to {describeState(choice.state, choice)}?
        </p>
        <div className="flex gap-2">
          <Button
            onClick={() => {
              confirm.current?.close();
              onSave(choice);
            }}
          >
            Change {flag.key}
          </Button>
          <Button variant="ghost" onClick={() => confirm.current?.close()}>
            Cancel
          </Button>
        </div>
      </dialog>
    </form>
  );
}
