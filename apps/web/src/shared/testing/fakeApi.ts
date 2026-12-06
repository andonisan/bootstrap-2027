interface FakeItem {
  id: string;
  title: string;
  dueDate: string | null;
  assignee: string | null;
  isDone: boolean;
  completedAt: string | null;
  isOverdue: boolean;
}

interface FakeList {
  id: string;
  name: string;
  items: FakeItem[];
}

type Body = Record<string, string | null>;

interface FakeFlag {
  key: string;
  description: string;
  owner: string;
  kind: string;
  removeBy: string | null;
  states: string[];
  state: string | null;
  audience: { roles: string[]; users: string[]; percentage: number };
  forcedOff: boolean;
  on: boolean;
  version: string | null;
}

const flag = (key: string, kind: string, states: string[], version: string | null): FakeFlag => ({
  key,
  description: `What ${key} does.`,
  owner: 'Todos',
  kind,
  removeBy: kind === 'Release' ? '2027-03-31' : null,
  states,
  state: version ? 'Off' : null,
  audience: { roles: [], users: [], percentage: 0 },
  forcedOff: false,
  on: kind === 'Release',
  version,
});

/** The catalog of the admin screen: a release flag set in configuration, an ops flag and a permission flag. */
export const fakeFlags = (): FakeFlag[] => [
  flag('due-dates', 'Release', [], null),
  flag('hide-completed', 'Permission', ['Off', 'On', 'Selected'], 'v1'),
  flag('live-refresh', 'Ops', ['Off', 'On'], 'v1'),
];

const json = (status: number, body: unknown) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });

const notFound = () => json(404, { title: 'Not found' });

const member = { name: 'Max Member', permissions: ['todos.lists.read', 'todos.lists.write'] };

export const admin = { name: 'Ada Admin', permissions: ['flags.manage', 'todos.lists.read', 'todos.lists.write'] };

interface FlagBody {
  state: string;
  roles: string[];
  users: string[];
  percentage: number;
}

/** What the API refuses before it saves: a percentage out of range, or a selected flag with nobody in its audience. */
function refusal(body: FlagBody) {
  if (body.percentage > 100) return { Percentage: ['The percentage is a whole number from 0 to 100.'] };
  if (body.state === 'Selected' && !body.roles.length && !body.users.length && !body.percentage)
    return { Audience: ['Choose who the flag is on for: a role, a user or a percentage above 0.'] };
  return null;
}

/** PUT /api/admin/flags/{key}: a stale If-Match is a 409 with the flag as it is now, as the API answers it. */
function changeFlag(target: FakeFlag, body: FlagBody, ifMatch: string | undefined) {
  if (ifMatch !== `"${target.version}"`)
    return json(409, {
      title: 'Someone changed the flag.',
      type: 'urn:bootstrap:conflict:flag.changed',
      current: target,
    });
  const errors = refusal(body);
  if (errors) return json(400, { title: 'One or more validation errors occurred.', errors });
  const selected = body.state === 'Selected';
  Object.assign(target, {
    state: body.state,
    audience: selected
      ? { roles: body.roles, users: body.users, percentage: body.percentage }
      : { roles: [], users: [], percentage: 0 },
    on: body.state !== 'Off',
    version: `v${Number(target.version?.slice(1)) + 1}`,
  });
  return json(200, target);
}

/** The API as the web sees it, signed in as a member unless session is null. */
export function fakeApi(
  lists: FakeList[] = [],
  features: string[] = ['due-dates'],
  session: { name: string; permissions: string[] } | null = member,
  flags: FakeFlag[] = fakeFlags(),
) {
  let next = 0;
  const id = () => `id-${++next}`;
  const summary = (list: FakeList) => ({
    id: list.id,
    name: list.name,
    itemCount: list.items.length,
    doneCount: list.items.filter((item) => item.isDone).length,
  });

  const changeItem = (item: FakeItem, action: string, body: Body) => {
    if (action === 'complete') Object.assign(item, { isDone: true, completedAt: '2027-03-01T09:00:00Z' });
    if (action === 'reopen') Object.assign(item, { isDone: false, completedAt: null });
    if (action === 'assignee') item.assignee = body.assignee ?? null;
    if (action === 'due-date') item.dueDate = body.dueDate ?? null;
    return json(200, item);
  };

  const onLists = (method: string, body: Body) => {
    if (method === 'GET') return json(200, lists.map(summary));
    if (!body.name) return json(400, { title: 'One or more validation errors occurred.' });
    const list = { id: id(), name: body.name, items: [] };
    lists.push(list);
    return json(201, summary(list));
  };

  const addItem = (list: FakeList, body: Body) => {
    const item = {
      id: id(),
      title: body.title ?? '',
      dueDate: body.dueDate ?? null,
      assignee: body.assignee ?? null,
      isDone: false,
      completedAt: null,
      isOverdue: false,
    };
    list.items.push(item);
    return json(201, item);
  };

  const onList = (method: string, list: FakeList, [itemId, action]: string[], body: Body) => {
    if (method === 'GET') return json(200, list);
    if (!itemId) return addItem(list, body);
    const item = list.items.find((candidate) => candidate.id === itemId);
    return item && action ? changeItem(item, action, body) : notFound();
  };

  const onFlags = (method: string, key: string | undefined, body: unknown, ifMatch: string | undefined) => {
    if (!session?.permissions.includes('flags.manage')) return json(403, { title: 'Forbidden' });
    if (method === 'GET') return json(200, { roles: ['admin', 'member'], flags });
    const target = flags.find((candidate) => candidate.key === key);
    return target ? changeFlag(target, body as FlagBody, ifMatch) : notFound();
  };

  const route = (method: string, path: string, body: Body, ifMatch?: string) => {
    if (path === '/auth/user') return session ? json(200, session) : json(401, { title: 'Unauthorized' });
    if (!session) return json(401, { title: 'Unauthorized' });
    if (path === '/api/features') return json(200, features);
    if (path.startsWith('/api/admin/flags')) return onFlags(method, path.split('/')[4], body, ifMatch);
    const [, , listId, , ...rest] = path.split('/').filter(Boolean);
    if (!listId) return onLists(method, body);
    const list = lists.find((candidate) => candidate.id === listId);
    return list ? onList(method, list, rest, body) : notFound();
  };

  const fetch = (input: RequestInfo | URL, init?: RequestInit) => {
    const body = init?.body ? JSON.parse(String(init.body)) : {};
    const ifMatch = (init?.headers as Record<string, string> | undefined)?.['If-Match'];
    return Promise.resolve(route(init?.method ?? 'GET', String(input), body, ifMatch));
  };

  return { lists, flags, fetch };
}
