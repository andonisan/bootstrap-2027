import { useQuery } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { ApiError } from '@/shared/api';
import { Button, Card } from '@/shared/ui';
import { type AdminFlag, conflictOf, type FlagChoice, flagsQuery, useChangeFlag } from '../api/flagsApi';
import { describeState } from './describe';
import { type FieldErrors, FlagForm } from './FlagForm';

const KINDS: Record<AdminFlag['kind'], string> = {
  Release: 'Release: unfinished work, set in the configuration of each deploy',
  Ops: 'Ops: off or on for everyone',
  Experiment: 'Experiment: set in the configuration of each deploy',
  Permission: 'Permission: off, on, or on for a selected audience',
};

function About({ flag }: { flag: AdminFlag }) {
  return (
    <div className="mb-3 flex flex-col gap-1">
      <h2 className="font-semibold">{flag.key}</h2>
      <p className="text-sm">{flag.description}</p>
      <p className="text-sm text-muted-foreground">
        {KINDS[flag.kind]}. Owner {flag.owner}.{flag.removeBy && ` Remove by ${flag.removeBy}.`} It is{' '}
        {flag.on ? 'on' : 'off'} for you now.
      </p>
      {flag.forcedOff && (
        <p className="text-sm font-medium text-danger">
          The kill switch in configuration holds this flag off, whatever is chosen here.
        </p>
      )}
    </div>
  );
}

/**
 * The admin screen of the feature flags. The page waits for the server's values before it shows a form. A save is
 * confirmed in a dialog and refused while another is on its way. A polite status region says what was saved; the
 * alert region and a dialog speak only when someone else changed the flag first (a 409). Both regions are in the page
 * from the start, so a screen reader announces what appears in them.
 */
export function FlagsPage() {
  const catalog = useQuery(flagsQuery());
  const change = useChangeFlag();
  const [saved, setSaved] = useState('');
  const [conflict, setConflict] = useState<AdminFlag | null>(null);
  const conflictDialog = useRef<HTMLDialogElement>(null);

  const save = (flag: AdminFlag, choice: FlagChoice) => {
    if (change.isPending) return;
    setSaved('');
    setConflict(null);
    change.mutate(
      { flag, choice },
      {
        onSuccess: (view) => setSaved(`Saved: ${view.key} is ${describeState(view.state, view.audience)}.`),
        onError: (error) => {
          const current = conflictOf(error);
          if (!current) return;
          setConflict(current);
          conflictDialog.current?.showModal();
        },
      },
    );
  };

  const failureOf = (flag: AdminFlag) => {
    const error = change.variables?.flag.key === flag.key ? change.error : null;
    if (!error || conflictOf(error)) return { errors: {}, failure: null };
    const errors: FieldErrors = error instanceof ApiError && error.status === 400 ? error.errors : {};
    return { errors, failure: Object.keys(errors).length ? null : error.message };
  };

  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-xl font-semibold">Feature flags</h1>
      <p role="status" className="text-sm">
        {saved}
      </p>
      <p role="alert" className="text-sm font-medium text-danger">
        {conflict && `${conflict.key} was changed by someone else first. Nothing was saved.`}
      </p>
      {catalog.isPending && <p className="text-sm text-muted-foreground">Loading…</p>}
      {catalog.isError && <p className="text-sm text-danger">The flags could not be loaded.</p>}
      <ul className="flex flex-col gap-4">
        {catalog.data?.flags.map((flag) => (
          <li key={flag.key}>
            <Card>
              <About flag={flag} />
              {flag.states.length > 0 ? (
                <FlagForm
                  key={`${flag.key}:${flag.version}`}
                  flag={flag}
                  roles={catalog.data.roles}
                  onSave={(choice) => save(flag, choice)}
                  {...failureOf(flag)}
                />
              ) : (
                <p className="text-sm text-muted-foreground">Its state is set in configuration, not here.</p>
              )}
            </Card>
          </li>
        ))}
      </ul>
      <dialog
        ref={conflictDialog}
        aria-labelledby="flag-conflict"
        className="m-auto rounded-lg border border-border bg-surface p-4 text-foreground backdrop:bg-black/50"
      >
        <h2 id="flag-conflict" className="mb-2 font-semibold">
          {conflict?.key} changed while you were choosing
        </h2>
        <p className="mb-4 text-sm">
          It is {conflict ? describeState(conflict.state, conflict.audience) : ''} now. The form shows it as it is:
          choose again if you still want to change it.
        </p>
        <Button onClick={() => conflictDialog.current?.close()}>Review {conflict?.key}</Button>
      </dialog>
    </div>
  );
}
