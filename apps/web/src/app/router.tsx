import { createRootRoute, createRoute, createRouter, Outlet } from '@tanstack/react-router';
import { ListPage } from '@/pages/list';
import { ListsPage } from '@/pages/lists';
import { ThemeToggle } from '@/shared/ui';

function Layout() {
  return (
    <div className="mx-auto flex min-h-screen max-w-3xl flex-col gap-6 px-4 py-6">
      <header className="flex items-center justify-between">
        <span className="font-semibold">Bootstrap</span>
        <ThemeToggle />
      </header>
      <main>
        <Outlet />
      </main>
    </div>
  );
}

const rootRoute = createRootRoute({ component: Layout });

const listsRoute = createRoute({ getParentRoute: () => rootRoute, path: '/', component: ListsPage });

const listRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/lists/$listId',
  component: function ListRoute() {
    const { listId } = listRoute.useParams();
    return <ListPage listId={listId} />;
  },
});

export const routeTree = rootRoute.addChildren([listsRoute, listRoute]);

export const router = createRouter({ routeTree });

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router;
  }
}
