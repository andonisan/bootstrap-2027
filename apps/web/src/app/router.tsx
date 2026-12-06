import type { QueryClient } from '@tanstack/react-query';
import {
  createRootRouteWithContext,
  createRoute,
  createRouter,
  Link,
  Outlet,
  type RouterHistory,
  redirect,
} from '@tanstack/react-router';
import { FlagsPage } from '@/pages/flags';
import { ListPage } from '@/pages/list';
import { ListsPage } from '@/pages/lists';
import { canManageFlags, type Session, SIGN_OUT_URL, sessionQuery, signInUrl } from '@/shared/api';
import { Button, ThemeToggle } from '@/shared/ui';

export interface RouterContext {
  queryClient: QueryClient;
}

function Layout() {
  const { session } = rootRoute.useRouteContext();
  return (
    <div className="mx-auto flex min-h-screen max-w-3xl flex-col gap-6 px-4 py-6">
      <header className="flex items-center justify-between gap-4">
        <nav aria-label="Main" className="flex items-center gap-4">
          <Link to="/" className="font-semibold">
            Bootstrap
          </Link>
          {canManageFlags(session) && (
            <Link to="/admin/flags" className="text-sm text-muted-foreground hover:text-foreground">
              Flags
            </Link>
          )}
        </nav>
        <div className="flex items-center gap-2">
          {session && <SignedIn session={session} />}
          <ThemeToggle />
        </div>
      </header>
      <main>
        <Outlet />
      </main>
    </div>
  );
}

// Signing out is a form, not a fetch: the server ends the session and sends the page back to the start.
function SignedIn({ session }: { session: Session }) {
  return (
    <form method="post" action={SIGN_OUT_URL} className="flex items-center gap-2">
      <span className="text-sm">{session.name}</span>
      <Button type="submit" variant="ghost">
        Sign out
      </Button>
    </form>
  );
}

// The session goes into the router's context before any route loads, and every route below inherits it.
const rootRoute = createRootRouteWithContext<RouterContext>()({
  beforeLoad: async ({ context }) => ({ session: await context.queryClient.ensureQueryData(sessionQuery()) }),
  component: Layout,
  errorComponent: () => (
    <p role="alert" className="p-6">
      The server could not be reached. Reload the page to try again.
    </p>
  ),
});

// The pages that need a session: without one, the page goes to the server's sign-in and comes back here.
const signedInRoute = createRoute({
  getParentRoute: () => rootRoute,
  id: 'signed-in',
  beforeLoad: ({ context, location }) => {
    if (!context.session) throw redirect({ href: signInUrl(location.href), reloadDocument: true });
    return { session: context.session };
  },
});

const listsRoute = createRoute({ getParentRoute: () => signedInRoute, path: '/', component: ListsPage });

const listRoute = createRoute({
  getParentRoute: () => signedInRoute,
  path: '/lists/$listId',
  component: function ListRoute() {
    const { listId } = listRoute.useParams();
    return <ListPage listId={listId} />;
  },
});

// Only for whoever may manage the flags; anyone else goes back to the lists. The API refuses them all the same.
const flagsRoute = createRoute({
  getParentRoute: () => signedInRoute,
  path: '/admin/flags',
  beforeLoad: ({ context }) => {
    if (!canManageFlags(context.session)) throw redirect({ to: '/' });
  },
  component: FlagsPage,
});

export const routeTree = rootRoute.addChildren([signedInRoute.addChildren([listsRoute, listRoute, flagsRoute])]);

export const createAppRouter = (queryClient: QueryClient, history?: RouterHistory) =>
  createRouter({ routeTree, context: { queryClient }, ...(history ? { history } : {}) });

declare module '@tanstack/react-router' {
  interface Register {
    router: ReturnType<typeof createAppRouter>;
  }
}
