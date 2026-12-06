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

const json = (status: number, body: unknown) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });

const notFound = () => json(404, { title: 'Not found' });

const member = { name: 'Max Member', permissions: ['todos.lists.read', 'todos.lists.write'] };

/** The API as the web sees it, signed in as a member unless session is null. */
export function fakeApi(
  lists: FakeList[] = [],
  features: string[] = ['due-dates'],
  session: { name: string; permissions: string[] } | null = member,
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

  const route = (method: string, path: string, body: Body) => {
    if (path === '/auth/user') return session ? json(200, session) : json(401, { title: 'Unauthorized' });
    if (!session) return json(401, { title: 'Unauthorized' });
    if (path === '/api/features') return json(200, features);
    const [, , listId, , ...rest] = path.split('/').filter(Boolean);
    if (!listId) return onLists(method, body);
    const list = lists.find((candidate) => candidate.id === listId);
    return list ? onList(method, list, rest, body) : notFound();
  };

  const fetch = (input: RequestInfo | URL, init?: RequestInit) => {
    const body = init?.body ? JSON.parse(String(init.body)) : {};
    return Promise.resolve(route(init?.method ?? 'GET', String(input), body));
  };

  return { lists, fetch };
}
