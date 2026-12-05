import { useMutation, useQueryClient } from '@tanstack/react-query';
import { listApi, listKeys } from '@/entities/list';

export function useCreateList() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: listApi.createList,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: listKeys.all }),
  });
}
