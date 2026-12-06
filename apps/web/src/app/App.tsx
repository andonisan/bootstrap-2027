import { MutationCache, QueryCache, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { RouterProvider } from '@tanstack/react-router';
import { onUnauthorized } from '@/shared/api';
import { createAppRouter } from './router';

const queryClient = new QueryClient({
  queryCache: new QueryCache({ onError: (error) => onUnauthorized(error) }),
  mutationCache: new MutationCache({ onError: (error) => onUnauthorized(error) }),
});

const router = createAppRouter(queryClient);

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  );
}
